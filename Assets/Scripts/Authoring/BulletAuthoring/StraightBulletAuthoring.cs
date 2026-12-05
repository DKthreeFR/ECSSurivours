using Unity.Entities;
using UnityEngine;
using Unity.Transforms;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Burst;
using Unity.Collections;

#region 组件
public struct StraightBulletData : IComponentData
{
    public FixedString64Bytes WeaponId;
    public float MoveSpeed;
    public int AttackDamage;
    public Entity Owner;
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
      EnemyTagLookup = SystemAPI.GetComponentLookup<EnemyTag>(true),
      NetworkEnemyTagLookup = SystemAPI.GetComponentLookup<NetworkEnemyTag>(true),
      NetworkEnemyIdentityLookup = SystemAPI.GetComponentLookup<NetworkEnemyIdentity>(true),
      DamageBufferLookup = SystemAPI.GetBufferLookup<DamageThisFrame>(),
      HitIntentLookup = SystemAPI.GetBufferLookup<NetworkEnemyHitIntent>(),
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
  [ReadOnly] public ComponentLookup<NetworkEnemyTag> NetworkEnemyTagLookup;
  [ReadOnly] public ComponentLookup<NetworkEnemyIdentity> NetworkEnemyIdentityLookup;
  public BufferLookup<DamageThisFrame> DamageBufferLookup;
  public BufferLookup<NetworkEnemyHitIntent> HitIntentLookup;
  public ComponentLookup<DestroyEntityFlag> DestroyEntityFlagLookup;

  //和怪物碰撞玩家差不多 我们需要知道哪个是实体是哪个
  public void Execute(TriggerEvent triggerEvent)
  {
     Entity bulletEntity;
    Entity enemyEntity;
    //这表示的是 如果实体A上有子弹数据组件 那他就是子弹
    if (BulletDataLookup.HasComponent(triggerEvent.EntityA) &&
        (EnemyTagLookup.HasComponent(triggerEvent.EntityB) || NetworkEnemyTagLookup.HasComponent(triggerEvent.EntityB)))
    {
      bulletEntity = triggerEvent.EntityA;
      enemyEntity = triggerEvent.EntityB;
    }else if(BulletDataLookup.HasComponent(triggerEvent.EntityB) &&
             (EnemyTagLookup.HasComponent(triggerEvent.EntityA) || NetworkEnemyTagLookup.HasComponent(triggerEvent.EntityA)))
    {
      bulletEntity = triggerEvent.EntityB;
      enemyEntity = triggerEvent.EntityA;
    }
    else
    {
      return;
    }

    // 一次性子弹只产生一次命中；复合碰撞体的后续触发不能重复提交伤害。
    if (!DestroyEntityFlagLookup.HasComponent(bulletEntity) ||
        DestroyEntityFlagLookup.IsComponentEnabled(bulletEntity))
    {
      return;
    }

    var isNetworkEnemy = NetworkEnemyTagLookup.HasComponent(enemyEntity) &&
                         NetworkEnemyIdentityLookup.HasComponent(enemyEntity);
    if (isNetworkEnemy)
    {
      var owner = BulletDataLookup[bulletEntity].Owner;
      if (!HitIntentLookup.HasBuffer(owner))
      {
        return;
      }

      HitIntentLookup[owner].Add(new NetworkEnemyHitIntent
      {
        EnemyId = NetworkEnemyIdentityLookup[enemyEntity].EnemyId,
        WeaponId = BulletDataLookup[bulletEntity].WeaponId,
      });
    }
    else
    {
      // 单机敌人继续沿用原本地 DamageThisFrame 伤害链路。
      if (!DamageBufferLookup.HasBuffer(enemyEntity))
      {
        return;
      }

      DamageBufferLookup[enemyEntity].Add(new DamageThisFrame
      {
        Value = BulletDataLookup[bulletEntity].AttackDamage,
      });
    }

    //设置子弹销毁组件为true
    DestroyEntityFlagLookup.SetComponentEnabled(bulletEntity,true);
  }
}
#endregion
