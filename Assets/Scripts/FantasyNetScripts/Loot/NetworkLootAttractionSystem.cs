#if FANTASY_UNITY
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Scenes;
using Unity.Transforms;

/// <summary>
/// 让每枚网络掉落物按房间玩家自己的吸附属性飞行。
/// 只有本地玩家会发送拾取请求，远端玩家在这里仅作为其他客户端看到的视觉目标。
/// </summary>
[UpdateInGroup(typeof(SceneSystemGroup), OrderLast = true)]
[UpdateAfter(typeof(NetworkPlayerPickupStatsSyncSystem))]
[UpdateAfter(typeof(NetworkLootDisplaySystem))]
public partial struct NetworkLootAttractionSystem : ISystem
{
    /// <summary>每帧选择吸附目标，并把掉落物向目标玩家移动。</summary>
    public void OnUpdate(ref SystemState state)
    {
        var entityManager = state.EntityManager;
        var playerQuery = entityManager.CreateEntityQuery(
            ComponentType.ReadOnly<NetworkRoomPlayer>(),
            ComponentType.ReadOnly<LocalTransform>(),
            ComponentType.ReadOnly<PlayerExpPickInfo>());
        using var players = playerQuery.ToEntityArray(Allocator.Temp);
        if (players.Length == 0)
        {
            return;
        }

        var ecb = new EntityCommandBuffer(state.WorldUpdateAllocator);
        var deltaTime = SystemAPI.Time.DeltaTime;

        foreach (var (transform, lootEntity) in
                 SystemAPI.Query<RefRW<LocalTransform>>()
                     .WithAll<NetworkLootTag, NetworkLootVisual>()
                     .WithEntityAccess())
        {
            if (entityManager.HasComponent<NetworkLootPickupAnimation>(lootEntity))
            {
                // 服务端已经确认拾取，交给动画系统飞向拾取者，不能再被普通吸附改目标。
                continue;
            }

            var targetId = entityManager.HasComponent<NetworkLootAttractedTo>(lootEntity)
                ? entityManager.GetComponentData<NetworkLootAttractedTo>(lootEntity).RoomPlayerId
                : 0;
            var target = targetId != 0
                ? FindPlayer(entityManager, players, targetId)
                : Entity.Null;
            if (target == Entity.Null || IsDead(entityManager, target))
            {
                // 吸附目标由服务端快照决定；客户端没有目标时保持原地，等待下一份快照。
                continue;
            }

            if (entityManager.HasComponent<LocalPlayerTag>(target) &&
                PlayerSettlementInputUtility.IsLocked(entityManager, target))
                continue;

            var playerPosition = entityManager.GetComponentData<LocalTransform>(target).Position;
            var pickupInfo = entityManager.GetComponentData<PlayerExpPickInfo>(target);
            var speed = math.max(0f, pickupInfo.AttractionSpeed);
            if (speed <= 0f)
            {
                continue;
            }

            var offset = playerPosition - transform.ValueRO.Position;
            var step = math.min(math.length(offset), speed * deltaTime);
            transform.ValueRW.Position += math.normalizesafe(offset) * step;
        }

        ecb.Playback(entityManager);
    }

    /// <summary>按 RoomPlayerId 找到本地或远端玩家实体。</summary>
    private static Entity FindPlayer(EntityManager entityManager,
        NativeArray<Entity> players, long roomPlayerId)
    {
        foreach (var player in players)
        {
            if (entityManager.Exists(player) &&
                entityManager.GetComponentData<NetworkRoomPlayer>(player).RoomPlayerId == roomPlayerId)
            {
                return player;
            }
        }

        return Entity.Null;
    }

    /// <summary>死亡玩家不能继续吸附掉落物。</summary>
    private static bool IsDead(EntityManager entityManager, Entity player)
    {
        return entityManager.HasComponent<CharacterDead>(player) &&
               entityManager.IsComponentEnabled<CharacterDead>(player);
    }
}
#endif
