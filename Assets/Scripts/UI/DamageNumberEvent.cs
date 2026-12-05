using Unity.Entities;
using Unity.Mathematics;

/// <summary>已经结算的伤害表现，只保存数值和位置，不依赖目标实体的寿命。</summary>
public struct DamageNumberEvent : IBufferElementData
{
    public float Value;
    public float3 Position;
}

/// <summary>本地结算写入纯 ECS 缓冲；表现阶段统一消费，网络消息也在此汇入。</summary>
[UpdateInGroup(typeof(PresentationSystemGroup))]
public partial struct DamageNumberEventSystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        var entity = state.EntityManager.CreateEntity();
        state.EntityManager.AddBuffer<DamageNumberEvent>(entity);
    }

    public void OnUpdate(ref SystemState state)
    {
        var presenter = DamageNumberPresenter.Instance;
        var events = SystemAPI.GetSingletonBuffer<DamageNumberEvent>();
        foreach (var damage in events)
            presenter?.Show(damage);
        events.Clear();

#if FANTASY_UNITY
        var network = FantasyNetworkManager.Instance;
        if (network != null)
            while (network.TryDequeueDamageNumber(out var damage))
                presenter?.Show(damage);
#endif
    }
}
