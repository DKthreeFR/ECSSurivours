using Unity.Entities;
using Unity.Rendering;
using Unity.Scenes;

/// <summary>
/// 迁移期兜底隐藏 PlayerCore 的 ECS 网格。
/// 正式 PlayerCore 不应带任何网格；这个系统仍保留，防止旧预制体或复活逻辑重新显示占位网格。
/// </summary>
[UpdateInGroup(typeof(SceneSystemGroup), OrderLast = true)]
[UpdateAfter(typeof(PlayerSpawnSystem))]
public partial struct PlayerCoreRenderHideSystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<PlayerCoreTag>();
    }

    public void OnUpdate(ref SystemState state)
    {
        var entityManager = state.EntityManager;
        var ecb = new EntityCommandBuffer(state.WorldUpdateAllocator);
        // 只处理核心实例化时已有的旧渲染子实体。
        // 运行时加入的武器显示实体也可能进入 LinkedEntityGroup，不能把它们一起隐藏。
        foreach (var (_, player) in SystemAPI.Query<RefRO<PlayerCoreTag>>()
                     .WithNone<PlayerCoreRenderHidden>()
                     .WithEntityAccess())
        {
            Hide(entityManager, ecb, player);
            if (entityManager.HasBuffer<LinkedEntityGroup>(player))
            {
                var linked = entityManager.GetBuffer<LinkedEntityGroup>(player);
                for (var index = 0; index < linked.Length; index++)
                {
                    // LinkedEntityGroup[0] 通常就是根实体，根已经处理过，不能重复 AddComponent。
                    if (linked[index].Value != player)
                    {
                        Hide(entityManager, ecb, linked[index].Value);
                    }
                }
            }

            if (!entityManager.HasComponent<PlayerCoreRenderHidden>(player))
            {
                ecb.AddComponent<PlayerCoreRenderHidden>(player);
            }
        }

        ecb.Playback(entityManager);
    }

    private static void Hide(EntityManager entityManager, EntityCommandBuffer ecb, Entity entity)
    {
        if (entityManager.Exists(entity) && !entityManager.HasComponent<DisableRendering>(entity))
        {
            ecb.AddComponent<DisableRendering>(entity);
        }
    }
}
