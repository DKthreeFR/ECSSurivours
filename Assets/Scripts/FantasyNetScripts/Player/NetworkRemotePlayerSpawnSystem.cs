#if FANTASY_UNITY
using Unity.Collections;
using Unity.Entities;
using Unity.Entities.Serialization;
using Unity.Mathematics;
using Unity.Scenes;
using Unity.Transforms;
using UnityEngine;

/// <summary>
/// 根据 ECS 房间成员快照创建和清理远端玩家实体。
/// 这个系统只负责“实体存在和身份”；远端移动和武器显示由独立网络系统处理。
/// </summary>
[UpdateInGroup(typeof(SceneSystemGroup), OrderLast = true)]
[UpdateAfter(typeof(PlayerSpawnSystem))]
public partial struct NetworkRemotePlayerSpawnSystem : ISystem
{
    /// <summary>
    /// 声明系统依赖玩家预制体的生成配置实体。
    /// 配置实体来自 GameScene SubScene，预制体加载完成前不会生成玩家。
    /// </summary>
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<PlayerSpawnRequest>();
    }

    /// <summary>
    /// 将当前房间 DynamicBuffer 中的每个远端成员映射为一个 ECS 玩家实体。
    /// 成员离开房间或网络身份失效时，对应的远端实体会被销毁。
    /// </summary>
    public void OnUpdate(ref SystemState state)
    {
        var entityManager = state.EntityManager;
        var hasRoomMembers = SystemAPI.TryGetSingletonEntity<NetworkRoomMembersState>(out var membersEntity);
        var hasValidRoom = hasRoomMembers &&
                           entityManager.GetComponentData<NetworkRoomMembersState>(membersEntity).IsValid &&
                           entityManager.HasBuffer<NetworkRoomMember>(membersEntity);
        var roomState = hasValidRoom
            ? entityManager.GetComponentData<NetworkRoomMembersState>(membersEntity)
            : default;

        using var currentMemberIds = new NativeHashSet<long>(
            hasValidRoom
                ? math.max(1, entityManager.GetBuffer<NetworkRoomMember>(membersEntity).Length)
                : 1,
            Allocator.Temp);

        if (hasValidRoom)
        {
            var members = entityManager.GetBuffer<NetworkRoomMember>(membersEntity);
            for (var index = 0; index < members.Length; index++)
            {
                var member = members[index];
                if (member.RoomPlayerId != 0)
                {
                    currentMemberIds.Add(member.RoomPlayerId);
                }
            }
        }

        var ecb = new EntityCommandBuffer(state.WorldUpdateAllocator);
        using var existingRemoteIds = new NativeHashSet<long>(1, Allocator.Temp);
        var removedCount = 0;

        // 先清理已经不在最新成员快照中的远端实体，避免断线或换房间后旧模型残留。
        foreach (var (networkPlayer, remoteEntity) in
                 SystemAPI.Query<RefRO<NetworkRoomPlayer>>()
                     .WithAll<RemotePlayerTag>()
                     .WithEntityAccess())
        {
            var roomPlayerId = networkPlayer.ValueRO.RoomPlayerId;
            var shouldKeep = hasValidRoom &&
                             networkPlayer.ValueRO.IsValid &&
                             networkPlayer.ValueRO.RoomId == roomState.RoomId &&
                             currentMemberIds.Contains(roomPlayerId);

            // 同一个有效 RoomPlayerId 如果意外出现多个实体，只保留第一个，避免重复模型。
            var isDuplicate = shouldKeep &&
                              roomPlayerId != 0 &&
                              !existingRemoteIds.Add(roomPlayerId);
            if (!shouldKeep || isDuplicate)
            {
                DestroyLinkedEntityGroup(entityManager, ecb, remoteEntity);
                removedCount++;
            }
        }

        var spawnedCount = 0;

        // 本地与远端共享 PlayerPrefabLoadSystem 建立的“CharacterId -> ECS 预制体”映射。
        // 远端角色从服务端成员快照的 CharacterId 取预制体，绝不假定所有人都使用本地玩家的外观。
        foreach (var (request, loadStates) in
                 SystemAPI.Query<RefRO<PlayerSpawnRequest>, DynamicBuffer<PlayerPrefabLoadState>>())
        {
            var localSpawnPosition = request.ValueRO.SpawnPosition;
            foreach (var transform in SystemAPI.Query<LocalTransform>().WithAll<LocalPlayerTag>())
            {
                localSpawnPosition = transform.Position;
                break;
            }

            var remoteIndex = 0;
            if (hasValidRoom)
            {
                var members = entityManager.GetBuffer<NetworkRoomMember>(membersEntity);
                for (var memberIndex = 0; memberIndex < members.Length; memberIndex++)
                {
                    var member = members[memberIndex];
                    if (member.IsLocal || member.RoomPlayerId == 0 ||
                        existingRemoteIds.Contains(member.RoomPlayerId))
                    {
                        continue;
                    }

                    if (member.CharacterId.IsEmpty ||
                        !PlayerPrefabLoadSystem.TryGetPrefabRoot(
                            loadStates,
                            member.CharacterId,
                            out var prefabRoot) ||
                        !entityManager.Exists(prefabRoot))
                    {
                        // 角色预制体仍在异步加载时，保留本次成员快照，下一帧自然会再次尝试生成。
                        continue;
                    }

                    var remotePlayer = ecb.Instantiate(prefabRoot);

                    // PlayerTag 是现有输入、敌人波次和 UI 单例查询的本地玩家边界。
                    // 远端实例必须移除它，改用 RemotePlayerTag，避免出现多个 PlayerTag 单例。
                    ecb.RemoveComponent<PlayerTag>(remotePlayer);
                    ecb.AddComponent<RemotePlayerTag>(remotePlayer);
                    ecb.AddComponent(remotePlayer, new PlayerCharacterId
                    {
                        Value = member.CharacterId,
                    });
                    ecb.AddComponent<PlayerCoreTag>(remotePlayer);
                    // 每名远端玩家各自保存两份服务端位置，位置同步系统据此进行显示插值。
                    ecb.AddComponent<NetworkRemotePlayerInterpolationState>(remotePlayer);
                    ecb.AddComponent(remotePlayer, new NetworkRoomPlayer
                    {
                        RoomId = roomState.RoomId,
                        RoomPlayerId = member.RoomPlayerId,
                        IsValid = true
                    });
                    ecb.AddComponent(remotePlayer, new NetworkRemoteWeaponDisplay
                    {
                        WeaponId = member.WeaponId,
                        WeaponEntity = Entity.Null
                    });
                    // 环绕武器可能由多个显示实体组成，单独用 Buffer 记录它们，
                    // 这样更换武器或清理远端玩家时不会只留下其中一个实体。
                    ecb.AddBuffer<NetworkRemoteWeaponDisplayEntity>(remotePlayer);
                    ecb.SetName(remotePlayer, $"Player_Remote_{member.RoomPlayerId}");

                    if (entityManager.HasComponent<LocalTransform>(prefabRoot))
                    {
                        var transform = entityManager.GetComponentData<LocalTransform>(prefabRoot);
                        var remoteSpawnPosition = localSpawnPosition +
                                                  new float3((remoteIndex + 1) * 2f, 0f, 0f);

                        // 服务端位置快照使用地面坐标 Y=0，而 Player.prefab 的 Transform 原点在模型中心。
                        // 远端实体等待第一份快照时也要保持脚底落地，不能先以中心埋入地面生成。
                        remoteSpawnPosition.y = math.max(
                            remoteSpawnPosition.y,
                            NetworkPlayerPresentationConstants.PlayerCenterHeightAboveGround);
                        transform.Position = remoteSpawnPosition;
                        ecb.SetComponent(remotePlayer, transform);
                    }

                    existingRemoteIds.Add(member.RoomPlayerId);
                    remoteIndex++;
                    spawnedCount++;
                }
            }

            break;
        }

        ecb.Playback(entityManager);

        if (removedCount > 0)
        {
            Debug.Log($"[FantasyNetEcs] 远端玩家实体已清理: Count={removedCount}");
        }

        if (spawnedCount > 0)
        {
            Debug.Log($"[FantasyNetEcs] 远端玩家实体已生成: Count={spawnedCount}, RoomId={roomState.RoomId}");
        }
    }

    /// <summary>
    /// 销毁远端玩家根实体及其 LinkedEntityGroup 子实体。
    /// ECS 玩家预制体可能包含渲染、碰撞和武器子实体，必须整体清理。
    /// </summary>
    private static void DestroyLinkedEntityGroup(
        EntityManager entityManager,
        EntityCommandBuffer ecb,
        Entity rootEntity)
    {
        if (!entityManager.Exists(rootEntity))
        {
            return;
        }

        if (!entityManager.HasBuffer<LinkedEntityGroup>(rootEntity))
        {
            ecb.DestroyEntity(rootEntity);
            return;
        }

        var linkedEntities = entityManager.GetBuffer<LinkedEntityGroup>(rootEntity);
        for (var index = 0; index < linkedEntities.Length; index++)
        {
            var linkedEntity = linkedEntities[index].Value;
            if (entityManager.Exists(linkedEntity))
            {
                ecb.DestroyEntity(linkedEntity);
            }
        }
    }
}
#endif
