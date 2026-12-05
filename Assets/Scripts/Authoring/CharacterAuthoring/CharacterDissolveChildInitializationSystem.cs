using Unity.Entities;
using Unity.Rendering;
using Unity.Transforms;

#region System阶段
// 初始化角色子渲染实体的消融与受击材质参数
[UpdateInGroup(typeof(InitializationSystemGroup))]
public partial struct CharacterDissolveChildInitializationSystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        // 退出 GameScene 时不再为即将销毁的玩家子实体记录新的 ECB 命令。
        // 退出开始前已经记录的命令会在等待期间正常播放，之后再安全销毁玩家。
        if (PlayerSpawnSystem.RuntimeCleanupRequested)
        {
            return;
        }

        var ecbSystem = SystemAPI.GetSingleton<BeginInitializationEntityCommandBufferSystem.Singleton>();
        var ecb = ecbSystem.CreateCommandBuffer(state.WorldUnmanaged);

        foreach (var (linkedEntities, ownerEntity) in
                 SystemAPI.Query<DynamicBuffer<LinkedEntityGroup>>()
                     .WithAll<CharacterDissolveState>()
                     .WithEntityAccess())
        {
            foreach (var linkedEntity in linkedEntities)
            {
                AddDissolveComponents(ref state, ecb, ownerEntity, linkedEntity.Value);
            }
        }

        foreach (var (children, ownerEntity) in
                 SystemAPI.Query<DynamicBuffer<Child>>()
                     .WithAll<CharacterDissolveState>()
                     .WithEntityAccess())
        {
            foreach (var child in children)
            {
                AddDissolveComponents(ref state, ecb, ownerEntity, child.Value);
            }
        }
    }

    // 为渲染子实体添加材质参数和根实体归属
    private static void AddDissolveComponents(
        ref SystemState state,
        EntityCommandBuffer ecb,
        Entity ownerEntity,
        Entity childEntity)
    {
        if (childEntity == ownerEntity || !state.EntityManager.HasComponent<MaterialMeshInfo>(childEntity))
        {
            return;
        }

        if (!state.EntityManager.HasComponent<CharacterDissolveAmount>(childEntity))
        {
            ecb.AddComponent(childEntity, new CharacterDissolveAmount { Value = 0f });
        }

        if (!state.EntityManager.HasComponent<CharacterHitFlashAmount>(childEntity))
        {
            ecb.AddComponent(childEntity, new CharacterHitFlashAmount { Value = 0f });
        }

        if (!state.EntityManager.HasComponent<CharacterDissolveOwner>(childEntity))
        {
            ecb.AddComponent(childEntity, new CharacterDissolveOwner
            {
                Owner = ownerEntity,
            });
        }
    }
}
#endregion
