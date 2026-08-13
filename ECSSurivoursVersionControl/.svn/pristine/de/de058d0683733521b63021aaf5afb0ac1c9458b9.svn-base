using Unity.Entities;
using Unity.Transforms;
// 1. 定义一个标记组件
public struct DestroyEntityFlag : IComponentData, IEnableableComponent { }

// 2. 定义处理销毁逻辑的系统
[UpdateInGroup(typeof(SimulationSystemGroup), OrderLast = true)]
[UpdateBefore(typeof(EndSimulationEntityCommandBufferSystem))]
public partial struct DestroyEntitySystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        // 声明依赖关系，确保系统运行时 ECB 系统已准备就绪
        state.RequireForUpdate<EndSimulationEntityCommandBufferSystem.Singleton>();
    }

    public void OnUpdate(ref SystemState state)
    {
        // 获取命令缓冲系统
        var endEcbSystem = SystemAPI.GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>();
        // 创建一个可以在多线程中安全使用的命令缓冲区
        var endEcb = endEcbSystem.CreateCommandBuffer(state.WorldUnmanaged);

        // 遍历所有拥有 DestroyEntityFlag 组件的实体
        foreach (var (_, entity) in SystemAPI.Query<DestroyEntityFlag>().WithEntityAccess())
        {
          if (SystemAPI.HasComponent<PlayerTag>(entity))
      {
        //TODO:如果销毁的实体 是玩家实体 那就打开游戏结束界面
      }
      //如果要销毁的实体有子实体 则也销毁子实体
       if (SystemAPI.HasBuffer<Child>(entity))
    {
        var children = SystemAPI.GetBuffer<Child>(entity);

        foreach (var child in children)
        {
            endEcb.DestroyEntity(child.Value);
        }
    }
            // 将“销毁该实体”的命令写入缓冲区，而不是立即销毁
            endEcb.DestroyEntity(entity);
        }
    }
}