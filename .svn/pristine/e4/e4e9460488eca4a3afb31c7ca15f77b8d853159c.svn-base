using Unity.Entities;
using Unity.Physics;

#region System阶段
//统一死亡处理系统 根据死亡标记组件和死亡处理组件判断是否需要销毁实体
//差异化玩家和敌人死亡处理
[UpdateInGroup(typeof(SimulationSystemGroup), OrderLast = true)]
[UpdateBefore(typeof(DestroyEntitySystem))]
public partial struct CharacterDeathSystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        var handledLookup = SystemAPI.GetComponentLookup<CharacterDeathHandled>();
       
        //查询碰撞组件状态相关组件
        var collisionStateLookup = SystemAPI.GetComponentLookup<CharacterCollisionState>();
        //创建实体命令缓冲区
        var endSimulation = SystemAPI.GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>();
        var ecb = endSimulation.CreateCommandBuffer(state.WorldUnmanaged);

        //只查询CharacterDead实体组件
        foreach (var (dead, entity) in SystemAPI.Query<EnabledRefRW<CharacterDead>>()
                .WithEntityAccess())
        {
          //如果没死直接跳过
            if (!dead.ValueRO)
            {
                continue;
            }
            //如果已经开始死亡处理系统 则继续不执行下面的内容
            if (handledLookup.IsComponentEnabled(entity))
            {
                continue;
            }
            //开启死亡处理系统
            handledLookup.SetComponentEnabled(entity, true);

            // 死亡时始终移除当前 Collider。无敌期间已保存原始 Collider 时，当前 Collider 是临时副本，不能覆盖原始引用。
            //死亡时暂存玩家的原始碰撞体 重生系统中会先为玩家添加一个屏蔽敌人层级的临时碰撞体 无敌时间结束后会把原始碰撞体还给玩家
            if (collisionStateLookup.HasComponent(entity) && state.EntityManager.HasComponent<PhysicsCollider>(entity))
            {
                var collisionState = collisionStateLookup[entity];
                if (!collisionState.HasStoredCollider)
                {
                    collisionState.Collider = state.EntityManager.GetComponentData<PhysicsCollider>(entity);
                    collisionState.HasStoredCollider = true;
                    collisionStateLookup[entity] = collisionState;
                }

                ecb.RemoveComponent<PhysicsCollider>(entity);
            }

           //如果不是玩家就销毁实体 这个放在了DissolveSystem系统中
        }
    }
}
#endregion
