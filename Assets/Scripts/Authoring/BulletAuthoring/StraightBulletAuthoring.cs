using Unity.Entities;
using UnityEngine;
using Unity.Transforms;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Collections;
using Unity.Burst;

#region 组件
public struct StraightBulletData : IComponentData
{
    public float MoveSpeed;
    public int AttackDamage;
}
#endregion

#region Baker阶段
// 编辑器挂载脚本。最终速度和伤害由生成它的武器写入。
public class StraightBulletAuthoring : BulletAuthoringBase
{
    // 3. Baker 负责将 Authoring 的数据转换到 Entity
    private class Baker : Baker<StraightBulletAuthoring>
    {
        public override void Bake(StraightBulletAuthoring authoring)
        {
            var entity = GetEntity(TransformUsageFlags.Dynamic);
            AddComponent(entity, new StraightBulletData());

            //添加销毁组件
            AddComponent<DestroyEntityFlag>(entity);
            SetComponentEnabled<DestroyEntityFlag>(entity,false);

        }
    }
}
#endregion

#region System阶段
//朝着生成后的目标方向移动
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateBefore(typeof(PhysicsSystemGroup))]
[BurstCompile]
public partial struct MoveBulletSystem : ISystem
{
  [BurstCompile]
  public void OnUpdate(ref SystemState state)
  {
    state.Dependency = new MoveBulletJob
    {
      DeltaTime = SystemAPI.Time.DeltaTime,
    }.ScheduleParallel(state.Dependency);
  }
}
#endregion

#region Job阶段
[BurstCompile]
public partial struct MoveBulletJob : IJobEntity
{
  public float DeltaTime;

  public void Execute(ref LocalTransform transform, in StraightBulletData bulletData)
  {
    transform.Position += transform.Forward() * bulletData.MoveSpeed * DeltaTime;
  }
}
#endregion

#region System阶段
//让系统在这之后更新
[UpdateInGroup(typeof(PhysicsSystemGroup))]
[UpdateAfter(typeof(PhysicsSimulationGroup))]
[UpdateBefore(typeof(AfterPhysicsSystemGroup))]
//子弹攻击系统
[BurstCompile]
public partial struct BulletAttackSystem : ISystem
{
  [BurstCompile]
  public void OnUpdate(ref SystemState state)
  {
    var attackJob =  new BulletAttackJob
    {
      BulletDataLookup = SystemAPI.GetComponentLookup<StraightBulletData>(),
      EnemyTagLookup = SystemAPI.GetComponentLookup<EnemyTag>(),
      DamageBufferLookup = SystemAPI.GetBufferLookup<DamageThisFrame>(),
      DestroyEntityFlagLookup = SystemAPI.GetComponentLookup<DestroyEntityFlag>(),
    };
    var simulationSingleton = SystemAPI.GetSingleton<SimulationSingleton>();
    state.Dependency = attackJob.Schedule(simulationSingleton,state.Dependency);
  }
}
#endregion

#region Job阶段
[BurstCompile]
public partial struct BulletAttackJob : ITriggerEventsJob
{
  [ReadOnly] public ComponentLookup<StraightBulletData> BulletDataLookup;
  [ReadOnly] public ComponentLookup<EnemyTag> EnemyTagLookup;
  public BufferLookup<DamageThisFrame> DamageBufferLookup;
  public ComponentLookup<DestroyEntityFlag> DestroyEntityFlagLookup;

  //和怪物碰撞玩家差不多 我们需要知道哪个是实体是哪个
  public void Execute(TriggerEvent triggerEvent)
  {
     Entity bulletEntity;
    Entity enemyEntity;
    //这表示的是 如果实体A上有子弹数据组件 那他就是子弹
    if (BulletDataLookup.HasComponent(triggerEvent.EntityA) && EnemyTagLookup.HasComponent(triggerEvent.EntityB))
    {
      bulletEntity = triggerEvent.EntityA;
      enemyEntity = triggerEvent.EntityB;
    }else if(BulletDataLookup.HasComponent(triggerEvent.EntityB) && EnemyTagLookup.HasComponent(triggerEvent.EntityA))
    {
      bulletEntity = triggerEvent.EntityB;
      enemyEntity = triggerEvent.EntityA;
    }
    else
    {
      return;
    }

    var attackDamage = BulletDataLookup[bulletEntity].AttackDamage;
    //防御性检测 避免没有导致报错
    if (!DamageBufferLookup.HasBuffer(enemyEntity))
    {
      return;
    }

    if (!DestroyEntityFlagLookup.HasComponent(bulletEntity))
    {
      return;
    }

    var enemyDamagerBuffer = DamageBufferLookup[enemyEntity];

    //添加伤害
    enemyDamagerBuffer.Add(new DamageThisFrame
    {
      Value = attackDamage,
    });
    //设置子弹销毁组件为true
    DestroyEntityFlagLookup.SetComponentEnabled(bulletEntity,true);
  }
}
#endregion
