using Unity.Entities;

#region 组件
// 销毁实体标记
public struct DestroyEntityFlag : IComponentData, IEnableableComponent
{
}
#endregion

#region System阶段
// 统一处理实体销毁
[UpdateInGroup(typeof(SimulationSystemGroup), OrderLast = true)]
[UpdateBefore(typeof(EndSimulationEntityCommandBufferSystem))]
public partial struct DestroyEntitySystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<EndSimulationEntityCommandBufferSystem.Singleton>();
    }

    public void OnUpdate(ref SystemState state)
    {
        var endSimulation = SystemAPI.GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>();
        var ecb = endSimulation.CreateCommandBuffer(state.WorldUnmanaged);

        foreach (var (_, entity) in SystemAPI.Query<DestroyEntityFlag>().WithEntityAccess())
        {
            // LinkedEntityGroup 包含角色根实体及其所有烘焙出来的子实体
            if (SystemAPI.HasBuffer<LinkedEntityGroup>(entity))
            {
                var linkedEntities = SystemAPI.GetBuffer<LinkedEntityGroup>(entity);
                foreach (var linkedEntity in linkedEntities)
                {
                    if (linkedEntity.Value != entity)
                    {
                        ecb.DestroyEntity(linkedEntity.Value);
                    }
                }
            }

            ecb.DestroyEntity(entity);
        }
    }
}
#endregion
