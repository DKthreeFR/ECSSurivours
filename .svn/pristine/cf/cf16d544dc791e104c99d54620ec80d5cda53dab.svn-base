#if FANTASY_UNITY
using Unity.Entities;

/// <summary>把服务端返回的玩家运行属性统一写入当前客户端 ECS。</summary>
public static class NetworkRuntimeStatsApplier
{
    /// <summary>应用生命、移速和拾取相关的服务端权威数值。</summary>
    public static void Apply(Entity playerEntity, int maxHp, int currentHp,
        float moveSpeed, float pickupRange, float pickupSpeed)
    {
        var world = World.DefaultGameObjectInjectionWorld;
        if (world == null || !world.IsCreated)
        {
            return;
        }

        var entityManager = world.EntityManager;
        if (entityManager.HasComponent<CharacterMaxHp>(playerEntity))
        {
            var value = entityManager.GetComponentData<CharacterMaxHp>(playerEntity);
            value.Value = maxHp;
            entityManager.SetComponentData(playerEntity, value);
        }

        if (entityManager.HasComponent<CharacterCurrentHp>(playerEntity))
        {
            var value = entityManager.GetComponentData<CharacterCurrentHp>(playerEntity);
            value.Value = currentHp;
            entityManager.SetComponentData(playerEntity, value);
        }

        if (entityManager.HasComponent<CharacterMoveSpeed>(playerEntity))
        {
            var value = entityManager.GetComponentData<CharacterMoveSpeed>(playerEntity);
            value.Value = moveSpeed;
            entityManager.SetComponentData(playerEntity, value);
        }

        if (entityManager.HasComponent<PlayerExpPickInfo>(playerEntity))
        {
            var value = entityManager.GetComponentData<PlayerExpPickInfo>(playerEntity);
            value.AttractionRadius = pickupRange;
            value.AttractionSpeed = pickupSpeed;
            entityManager.SetComponentData(playerEntity, value);
        }
    }
}
#endif
