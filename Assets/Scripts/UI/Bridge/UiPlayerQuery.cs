using System;
using Unity.Entities;

/// <summary>持有单个 UI 的玩家查询；World 重建后重建查询，销毁时只释放仍有效的查询。</summary>
internal sealed class UiPlayerQuery<TTag> : IDisposable where TTag : unmanaged, IComponentData
{
    public World World { get; private set; }
    private EntityQuery query;
    private bool created;

    public bool TryGet(out Entity player)
    {
        player = Entity.Null;
        if (World == null || !World.IsCreated)
        {
            World = Unity.Entities.World.DefaultGameObjectInjectionWorld;
            created = false;
        }
        if (World == null || !World.IsCreated) return false;
        if (!created)
        {
            query = World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<TTag>());
            created = true;
        }
        return query.TryGetSingletonEntity<TTag>(out player);
    }

    public void Dispose()
    {
        if (created && World != null && World.IsCreated) query.Dispose();
        created = false;
    }
}
