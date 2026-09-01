#if FANTASY_UNITY
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using UnityEngine;

/// <summary>
/// 把服务端玩家生命快照应用到本地和远端玩家实体。
/// 网络层只提供纯数据；本系统统一负责 HP、死亡标记、碰撞、攻击状态和视觉表现。
/// </summary>
[UpdateInGroup(typeof(SimulationSystemGroup), OrderLast = true)]
[UpdateAfter(typeof(NetworkPlayerIdentityBindingSystem))]
[UpdateAfter(typeof(NetworkLocalPlayerPredictionSystem))]
[UpdateAfter(typeof(CharacterDeathSystem))]
public partial struct NetworkPlayerHealthSyncSystem : ISystem
{
    private int lastLoggedHp;
    private bool lastLoggedDead;

    /// <summary>声明系统依赖网络位置快照。</summary>
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<NetworkPlayerPositionState>();
        lastLoggedHp = int.MinValue;
    }

    /// <summary>按 RoomPlayerId 应用当前房间的完整生命快照。</summary>
    public void OnUpdate(ref SystemState state)
    {
        if (!SystemAPI.TryGetSingletonEntity<NetworkPlayerPositionState>(out var snapshotEntity))
        {
            return;
        }

        var entityManager = state.EntityManager;
        var snapshotState = entityManager.GetComponentData<NetworkPlayerPositionState>(snapshotEntity);
        if (!snapshotState.IsValid || !entityManager.HasBuffer<NetworkPlayerPosition>(snapshotEntity))
        {
            return;
        }

        var snapshots = entityManager.GetBuffer<NetworkPlayerPosition>(snapshotEntity);
        var ecb = new EntityCommandBuffer(state.WorldUpdateAllocator);
        using var visited = new NativeHashSet<Entity>(64, Allocator.Temp);
        var localApplied = false;

        // 本地和远端统一从实体上的 NetworkRoomPlayer 反查服务端快照。
        // 查询只依赖网络身份，不要求预制体必须拥有全部生命组件；缺少某个可选组件时仍能隐藏模型。
        foreach (var (identity, entity) in
                 SystemAPI.Query<RefRO<NetworkRoomPlayer>>().WithEntityAccess())
        {
            var player = identity.ValueRO;
            if (!player.IsValid || player.RoomId != snapshotState.RoomId ||
                !TryFind(snapshots, player.RoomPlayerId, out var snapshot))
            {
                continue;
            }

            var isLocal = entityManager.HasComponent<LocalPlayerTag>(entity);
            Apply(entityManager, ecb, entity, player.RoomPlayerId, snapshot, isLocal, visited);
            localApplied |= isLocal;
        }

        // 玩家刚实例化时，身份绑定可能晚一帧；用网络身份单例补齐这一次同步。
        if (!localApplied &&
            SystemAPI.TryGetSingleton<NetworkPlayerIdentity>(out var localIdentity) &&
            localIdentity.IsValid && localIdentity.RoomId == snapshotState.RoomId &&
            TryFind(snapshots, localIdentity.RoomPlayerId, out var localSnapshot) &&
            SystemAPI.TryGetSingletonEntity<LocalPlayerTag>(out var localEntity))
        {
            Apply(entityManager, ecb, localEntity, localIdentity.RoomPlayerId,
                localSnapshot, true, visited);
        }

        ecb.Playback(entityManager);
    }

    /// <summary>
    /// 应用单个玩家的生命状态，并处理死亡停止、复活恢复和可见性。
    /// </summary>
    private void Apply(EntityManager entityManager, EntityCommandBuffer ecb, Entity entity,
        long roomPlayerId, NetworkPlayerPosition snapshot, bool isLocal,
        NativeHashSet<Entity> visited)
    {
        if (entity == Entity.Null || !entityManager.Exists(entity))
        {
            return;
        }

        if (snapshot.MaxHp > 0 && entityManager.HasComponent<CharacterMaxHp>(entity))
        {
            entityManager.SetComponentData(entity, new CharacterMaxHp { Value = snapshot.MaxHp });
        }

        if (entityManager.HasComponent<CharacterCurrentHp>(entity))
        {
            entityManager.SetComponentData(entity, new CharacterCurrentHp { Value = snapshot.CurrentHp });
        }

        if (entityManager.HasComponent<PlayerGold>(entity))
        {
            entityManager.SetComponentData(entity, new PlayerGold { Value = math.max(0, snapshot.Gold) });
        }

        if (entityManager.HasComponent<PlayerExperience>(entity))
        {
            entityManager.SetComponentData(entity, new PlayerExperience
            {
                Value = math.max(0f, snapshot.Experience)
            });
        }

        if (entityManager.HasComponent<PlayerLevelState>(entity))
        {
            var levelState = entityManager.GetComponentData<PlayerLevelState>(entity);
            levelState.Level = math.max(1, snapshot.Level);
            levelState.NextLevelExperience = math.max(0.1f, snapshot.NextLevelExperience);
            entityManager.SetComponentData(entity, new PlayerLevelState
            {
                Level = levelState.Level,
                ExperiencePerLevel = levelState.ExperiencePerLevel,
                NextLevelExperience = levelState.NextLevelExperience
            });
        }

        var isDead = snapshot.IsDead || snapshot.CurrentHp <= 0;
        if (entityManager.HasComponent<CharacterDead>(entity))
        {
            entityManager.SetComponentEnabled<CharacterDead>(entity, isDead);
        }

        SetVisuals(entityManager, ecb, entity, !isDead, visited);
        if (isDead)
        {
            StopPlayer(entityManager, entity);
            SetWeaponVisuals(entityManager, ecb, entity, false, visited);
            DestroyOwnedBullets(entityManager, ecb, entity);
        }
        else
        {
            RestorePlayer(entityManager, ecb, entity);
            SetWeaponVisuals(entityManager, ecb, entity, true, visited);
        }

        if (isLocal && entityManager.HasComponent<PlayerGameOver>(entity))
        {
            entityManager.SetComponentEnabled<PlayerGameOver>(entity, false);
        }

        // 诊断只记录本地玩家，避免多个远端玩家轮流覆盖同一组日志字段。
        if (isLocal &&
            (lastLoggedHp != snapshot.CurrentHp || lastLoggedDead != isDead))
        {
            lastLoggedHp = snapshot.CurrentHp;
            lastLoggedDead = isDead;
            Debug.Log($"[FantasyNetHealth] 玩家生命已应用: RoomPlayerId={roomPlayerId}, " +
                      $"Hp={snapshot.CurrentHp}/{snapshot.MaxHp}, Dead={isDead}");
        }
    }

    /// <summary>死亡时停止移动、攻击和速度，但保留实体接收复活快照。</summary>
    private static void StopPlayer(EntityManager entityManager, Entity entity)
    {
        if (entityManager.HasComponent<CharacterMoveDirection>(entity))
        {
            entityManager.SetComponentData(entity, new CharacterMoveDirection());
        }

        if (entityManager.HasComponent<Unity.Physics.PhysicsVelocity>(entity))
        {
            entityManager.SetComponentData(entity, new Unity.Physics.PhysicsVelocity());
        }

        if (entityManager.HasBuffer<NetworkEnemyHitIntent>(entity))
        {
            entityManager.GetBuffer<NetworkEnemyHitIntent>(entity).Clear();
        }

        if (entityManager.HasBuffer<NetworkWeaponFireIntent>(entity))
        {
            entityManager.GetBuffer<NetworkWeaponFireIntent>(entity).Clear();
        }
    }

    /// <summary>
    /// 切换玩家拥有的常驻武器表现。
    /// 环绕武器和领域武器是独立 ECS 实体，不一定属于玩家的 Child 层级，
    /// 因此要从玩家保存的引用中单独处理；死亡时只隐藏，复活时再显示。
    /// </summary>
    private static void SetWeaponVisuals(EntityManager entityManager, EntityCommandBuffer ecb,
        Entity player, bool visible, NativeHashSet<Entity> visited)
    {
        if (entityManager.HasBuffer<CircleBulletWeaponOrbitReference>(player))
        {
            var orbitReferences = entityManager.GetBuffer<CircleBulletWeaponOrbitReference>(player);
            for (var index = 0; index < orbitReferences.Length; index++)
            {
                SetVisuals(entityManager, ecb, orbitReferences[index].OrbitEntity, visible, visited);
            }
        }

        if (entityManager.HasComponent<AreaBulletWeaponReference>(player))
        {
            var areaEntity = entityManager.GetComponentData<AreaBulletWeaponReference>(player).AreaEntity;
            SetVisuals(entityManager, ecb, areaEntity, visible, visited);
        }
    }

    /// <summary>
    /// 玩家死亡时清理已经发射出去的本地直线子弹，避免复活后旧子弹继续飞行或造成伤害。
    /// 远端视觉子弹的 Owner 是 Entity.Null，因此不会被这里误删。
    /// </summary>
    private static void DestroyOwnedBullets(EntityManager entityManager, EntityCommandBuffer ecb,
        Entity player)
    {
        using var bullets = entityManager.CreateEntityQuery(
                Unity.Entities.ComponentType.ReadOnly<StraightBulletData>())
            .ToEntityArray(Allocator.Temp);

        foreach (var bullet in bullets)
        {
            if (!entityManager.Exists(bullet) ||
                entityManager.GetComponentData<StraightBulletData>(bullet).Owner != player)
            {
                continue;
            }

            ecb.DestroyEntity(bullet);
        }
    }

    /// <summary>复活时清除死亡表现并恢复死亡前保存的碰撞体。</summary>
    private static void RestorePlayer(EntityManager entityManager, EntityCommandBuffer ecb, Entity entity)
    {
        if (entityManager.HasComponent<CharacterDissolveAmount>(entity))
        {
            entityManager.SetComponentData(entity, new CharacterDissolveAmount { Value = 0f });
        }

        if (entityManager.HasComponent<CharacterDissolveState>(entity))
        {
            var dissolve = entityManager.GetComponentData<CharacterDissolveState>(entity);
            dissolve.Timer = 0f;
            entityManager.SetComponentData(entity, dissolve);
        }

        if (entityManager.HasComponent<CharacterDeathHandled>(entity))
        {
            entityManager.SetComponentEnabled<CharacterDeathHandled>(entity, false);
        }

        if (entityManager.HasComponent<CharacterCollisionState>(entity) &&
            !entityManager.HasComponent<Unity.Physics.PhysicsCollider>(entity))
        {
            var collision = entityManager.GetComponentData<CharacterCollisionState>(entity);
            if (collision.HasStoredCollider)
            {
                ecb.AddComponent(entity, collision.Collider);
                collision.HasStoredCollider = false;
                entityManager.SetComponentData(entity, collision);
            }
        }
    }

    /// <summary>递归切换根实体和所有渲染子实体的可见性，实体本身始终保留。</summary>
    private static void SetVisuals(EntityManager entityManager, EntityCommandBuffer ecb,
        Entity root, bool visible, NativeHashSet<Entity> visited)
    {
        if (!visited.Add(root) || !entityManager.Exists(root))
        {
            return;
        }

        SetRendering(entityManager, ecb, root, visible);
        if (entityManager.HasBuffer<LinkedEntityGroup>(root))
        {
            var linked = entityManager.GetBuffer<LinkedEntityGroup>(root);
            for (var index = 0; index < linked.Length; index++)
            {
                SetVisuals(entityManager, ecb, linked[index].Value, visible, visited);
            }
        }

        if (entityManager.HasBuffer<Unity.Transforms.Child>(root))
        {
            var children = entityManager.GetBuffer<Unity.Transforms.Child>(root);
            for (var index = 0; index < children.Length; index++)
            {
                SetVisuals(entityManager, ecb, children[index].Value, visible, visited);
            }
        }
    }

    /// <summary>只切换渲染组件，不禁用根实体，保证复活快照仍可应用。</summary>
    private static void SetRendering(EntityManager entityManager, EntityCommandBuffer ecb,
        Entity entity, bool visible)
    {
        if (!entityManager.Exists(entity))
        {
            return;
        }

        if (visible)
        {
            if (entityManager.HasComponent<DisableRendering>(entity))
            {
                ecb.RemoveComponent<DisableRendering>(entity);
            }

            if (entityManager.HasComponent<CharacterDissolveAmount>(entity))
            {
                ecb.SetComponent(entity, new CharacterDissolveAmount { Value = 0f });
            }
        }
        else if (!entityManager.HasComponent<DisableRendering>(entity))
        {
            ecb.AddComponent<DisableRendering>(entity);
        }
    }

    /// <summary>在线性快照 Buffer 中查找指定房间成员。</summary>
    private static bool TryFind(DynamicBuffer<NetworkPlayerPosition> snapshots,
        long roomPlayerId, out NetworkPlayerPosition result)
    {
        foreach (var snapshot in snapshots)
        {
            if (snapshot.RoomPlayerId == roomPlayerId)
            {
                result = snapshot;
                return true;
            }
        }

        result = default;
        return false;
    }
}
#endif
