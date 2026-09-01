#if FANTASY_UNITY
using Unity.Entities;
using Unity.Mathematics;
using Unity.Scenes;
using Unity.Transforms;

/// <summary>
/// 播放“掉落物飞向拾取者”的联机表现。
/// 这个系统只改变视觉位置，不给玩家直接增加金币或经验。
/// </summary>
[UpdateInGroup(typeof(SceneSystemGroup), OrderLast = true)]
[UpdateAfter(typeof(NetworkLootDisplaySystem))]
public partial struct NetworkLootPickupAnimationSystem : ISystem
{
    /// <summary>让已经确认拾取的掉落物飞向对应玩家，并在完成后销毁。</summary>
    public void OnUpdate(ref SystemState state)
    {
        var entityManager = state.EntityManager;
        var ecb = new EntityCommandBuffer(state.WorldUpdateAllocator);
        var deltaTime = SystemAPI.Time.DeltaTime;

        foreach (var (animation, transform, lootEntity) in
                 SystemAPI.Query<RefRW<NetworkLootPickupAnimation>, RefRW<LocalTransform>>()
                     .WithAll<NetworkLootTag>().WithEntityAccess())
        {
            if (!NetworkLootUtility.TryFindPlayer(entityManager, animation.ValueRO.RoomPlayerId, out var player) ||
                !entityManager.HasComponent<LocalTransform>(player))
            {
                continue;
            }

            var target = entityManager.GetComponentData<LocalTransform>(player).Position;
            var offset = target - transform.ValueRO.Position;
            var distance = math.length(offset);
            var step = math.min(distance, 16f * deltaTime);
            transform.ValueRW.Position += math.normalizesafe(offset) * step;
            animation.ValueRW.RemainingSeconds -= deltaTime;

            if (distance <= 0.12f || animation.ValueRO.RemainingSeconds <= 0f)
            {
                UnityEngine.Debug.Log(
                    $"[FantasyNetLoot] 拾取表现完成: RoomPlayerId={animation.ValueRO.RoomPlayerId}");
                NetworkLootUtility.DestroyLinked(entityManager, ecb, lootEntity);
            }
        }

        ecb.Playback(entityManager);
    }

}
#endif
