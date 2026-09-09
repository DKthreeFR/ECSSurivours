#if FANTASY_UNITY
using System.Collections.Generic;
using Unity.Entities;
using Unity.Scenes;

/// <summary>
/// 将本地成员的服务端武器快照应用到本地玩法实体。
/// 角色和武器预制体仍由本地 SO 提供，但所有运行时数值以服务端状态为准。
/// </summary>
[UpdateInGroup(typeof(SceneSystemGroup), OrderLast = true)]
[UpdateAfter(typeof(PlayerSpawnSystem))]
public partial struct NetworkLocalWeaponRuntimeSyncSystem : ISystem
{
    private Entity lastPlayer;
    private long lastRoomId;
    private long lastRoomPlayerId;
    private long lastWeaponSignature;
    // 联机重开不会重新加载 GameScene，本地玩家实体会跨越上一局和下一局。
    // 因此必须单独记住是否已经见过结算状态，才能在服务端恢复第 1 波时执行一次本地清理。
    private long observedWaveRoomId;
    private bool hasObservedWaveSettlement;
    private bool pendingMatchReset;

    public void OnCreate(ref SystemState state)
    {
        lastPlayer = Entity.Null;
        lastRoomId = long.MinValue;
        lastRoomPlayerId = long.MinValue;
        lastWeaponSignature = long.MinValue;
        observedWaveRoomId = long.MinValue;
        hasObservedWaveSettlement = false;
        pendingMatchReset = false;
        state.RequireForUpdate<PlayerSpawnRequest>();
    }

    public void OnUpdate(ref SystemState state)
    {
        var entityManager = state.EntityManager;
        if (!SystemAPI.TryGetSingletonEntity<NetworkRoomMembersState>(out var membersEntity) ||
            !SystemAPI.TryGetSingletonEntity<LocalPlayerTag>(out var player) ||
            !entityManager.HasComponent<NetworkRoomPlayer>(player) ||
            !entityManager.HasBuffer<NetworkRoomWeapon>(membersEntity))
        {
            return;
        }

        var room = entityManager.GetComponentData<NetworkRoomMembersState>(membersEntity);
        var localIdentity = entityManager.GetComponentData<NetworkRoomPlayer>(player);
        if (!room.IsValid || !localIdentity.IsValid || room.RoomId != localIdentity.RoomId)
        {
            return;
        }

        var weapons = entityManager.GetBuffer<NetworkRoomWeapon>(membersEntity);
        var signature = GetSignature(weapons, localIdentity.RoomPlayerId, out var weaponCount);
        // 新局开始的 Wave 快照和成员武器快照可能跨一个渲染帧到达。
        // 即使先看到了“第 1 波进行中”，也要等到完整初始武器列表可用后再清理，
        // 避免短暂空列表把本地玩家清成无武器状态。
        if (ObserveNewMatch(ref state, room.RoomId))
        {
            pendingMatchReset = true;
        }

        if (weaponCount == 0)
        {
            return;
        }

        var snapshots = CreateSnapshots(weapons, localIdentity.RoomPlayerId, weaponCount);
        NetworkWeaponRuntimeApplier.EnsureLocalMatchBaseline(entityManager, player);

        if (pendingMatchReset)
        {
            // 服务端已清空上一局结算并恢复初始武器；本地必须先销毁旧子弹、领域、
            // 环绕物和背包记录，不能只把新快照覆盖到旧组件上。
            NetworkWeaponRuntimeApplier.ResetLocalMatch(entityManager, player, snapshots);
            NetworkWeaponRuntimeApplier.Apply(entityManager, player, snapshots);
            pendingMatchReset = false;
            lastPlayer = player;
            lastRoomId = room.RoomId;
            lastRoomPlayerId = localIdentity.RoomPlayerId;
            lastWeaponSignature = signature;
            return;
        }

        if (lastPlayer == player && lastRoomId == room.RoomId &&
            lastRoomPlayerId == localIdentity.RoomPlayerId && lastWeaponSignature == signature)
        {
            return;
        }

        NetworkWeaponRuntimeApplier.Apply(entityManager, player, snapshots);
        lastPlayer = player;
        lastRoomId = room.RoomId;
        lastRoomPlayerId = localIdentity.RoomPlayerId;
        lastWeaponSignature = signature;
    }

    /// <summary>
    /// 只有同一房间内先收到结算、后收到第 1 波进行中，才认定服务端真正开始了一局新对局。
    /// 首次进房同样是第 1 波，但此前没有结算，因此绝不能误清理刚生成的玩家。
    /// </summary>
    private bool ObserveNewMatch(ref SystemState state, long roomId)
    {
        if (observedWaveRoomId != roomId)
        {
            observedWaveRoomId = roomId;
            hasObservedWaveSettlement = false;
        }

        if (!SystemAPI.TryGetSingleton<NetworkWaveState>(out var wave) ||
            !wave.IsValid || wave.RoomId != roomId)
        {
            return false;
        }

        if (wave.WaveState != 0)
        {
            hasObservedWaveSettlement = true;
            return false;
        }

        if (!hasObservedWaveSettlement || wave.CurrentWaveNumber != 1)
        {
            return false;
        }

        hasObservedWaveSettlement = false;
        return true;
    }

    /// <summary>把 ECS Buffer 中当前本地成员的完整服务端武器列表复制成托管快照。</summary>
    private static List<NetworkWeaponRuntimeSnapshot> CreateSnapshots(
        DynamicBuffer<NetworkRoomWeapon> weapons, long roomPlayerId, int capacity)
    {
        var snapshots = new List<NetworkWeaponRuntimeSnapshot>(capacity);
        for (var index = 0; index < weapons.Length; index++)
        {
            var weapon = weapons[index];
            if (weapon.RoomPlayerId != roomPlayerId)
            {
                continue;
            }

            snapshots.Add(new NetworkWeaponRuntimeSnapshot(
                weapon.WeaponId.ToString(), weapon.Level, weapon.AttackDamage,
                weapon.Cooldown, weapon.DetectionSize, weapon.BulletMoveSpeed,
                weapon.RotationSpeed, weapon.OrbitDistance, weapon.OrbitCount,
                weapon.AttackRange));
        }

        return snapshots;
    }

    private static long GetSignature(DynamicBuffer<NetworkRoomWeapon> weapons, long roomPlayerId,
        out int count)
    {
        var signature = roomPlayerId;
        count = 0;
        for (var index = 0; index < weapons.Length; index++)
        {
            var weapon = weapons[index];
            if (weapon.RoomPlayerId != roomPlayerId)
            {
                continue;
            }

            count++;
            signature = unchecked(signature * 31 + weapon.WeaponId.GetHashCode());
            signature = unchecked(signature * 31 + weapon.Level);
            signature = unchecked(signature * 31 + weapon.AttackDamage);
            signature = unchecked(signature * 31 + weapon.Cooldown.GetHashCode());
            signature = unchecked(signature * 31 + weapon.DetectionSize.GetHashCode());
            signature = unchecked(signature * 31 + weapon.BulletMoveSpeed.GetHashCode());
            signature = unchecked(signature * 31 + weapon.RotationSpeed.GetHashCode());
            signature = unchecked(signature * 31 + weapon.OrbitDistance.GetHashCode());
            signature = unchecked(signature * 31 + weapon.OrbitCount);
            signature = unchecked(signature * 31 + weapon.AttackRange.GetHashCode());
        }

        return unchecked(signature * 31 + count);
    }
}
#endif
