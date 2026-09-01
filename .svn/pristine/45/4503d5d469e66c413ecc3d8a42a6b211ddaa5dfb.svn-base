using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Entities;
using Unity.Transforms;
using Unity.Mathematics;
using Unity.Burst;
using UnityEditor.Build.Pipeline.Interfaces;
using Unity.Physics;
using Unity.Collections;
using Unity.Physics.Systems;

#region 组件
public struct EnemyTag : IComponentData{}
public struct EnemyAttackData : IComponentData
{
  //一次攻击造成的伤害值
  public float attackDamageValue;
  //攻击冷却时间 因为碰撞可能持续一直发生 所以我们要让这个碰撞有冷却时间
  public float CoolDownTime;
}
//冷却时间结束时间戳 IEnableableComponent 用来控制组件是否启用 启用时表示处于冷却不能攻击 未启用时表示可以攻击
public struct EnemyCooldownExpirationTimestamp: IComponentData, IEnableableComponent
{
  //用来存储过期时间戳
  public double Value;
}
#endregion


#region Baker阶段
[RequireComponent(typeof(CharacterAuthoring))]
public class EnemyAuthoring : MonoBehaviour
{
  //可匹配值的怪物伤害和攻击冷却
  public int AttackDamageValue;
  public float CoolDownTime;


  private class Baker : Baker<EnemyAuthoring>
  {
    public override void Bake(EnemyAuthoring authoring)
    {
      var entity = GetEntity(TransformUsageFlags.Dynamic);
      AddComponent<EnemyTag>(entity);
      // 这个标记让单机 A* 的查询找到普通近战敌人。
      // A* 移动系统只写 CharacterMoveDirection，攻击系统仍由本文件负责。
      AddComponent<SinglePlayerAStarMeleeTag>(entity);
      //添加敌人攻击组件
      AddComponent<EnemyAttackData>(entity, new EnemyAttackData
      {
        attackDamageValue = authoring.AttackDamageValue,
        CoolDownTime = authoring.CoolDownTime,
      });
      //添加敌人冷却时间结束时间戳组件 默认将启用 也就是怪物一开始生成时会处于一个冷却时间
      AddComponent<EnemyCooldownExpirationTimestamp>(entity);
      //我们将其设置为禁用 也就是怪物一生成时我们就可以进行攻击
      SetComponentEnabled<EnemyCooldownExpirationTimestamp>(entity, false);

   


    }
  }
}
#endregion
#region System阶段
[BurstCompile]
public partial struct EnemyMoveToPlayerSystem : ISystem
{
  public void OnCreate(ref SystemState state)
  {
    state.RequireForUpdate<PlayerTag>();
  }
  [BurstCompile]
  public void OnUpdate(ref SystemState state)
  {
    //获取玩家实体 如果一个标签组件只为一个特定实体所拥有 那么我们认为是一个单例实体 并能通过该API获取到实体
    var playerEntity = SystemAPI.GetSingletonEntity<PlayerTag>();
    var PlayerPotions = SystemAPI.GetComponent<LocalTransform>(playerEntity).Position;
    var deadLookup = SystemAPI.GetComponentLookup<CharacterDead>();
    var invulnerabilityLookup = SystemAPI.GetComponentLookup<PlayerInvulnerabilityState>(true);
    var moveToPlayerJob = new EnemyMoveToPlayerJob { 
      PlayerPosition = PlayerPotions,
      //用IsPlayerDead 检测玩家是否被标记为 死亡 玩家已死亡 则怪物不再追踪玩家
      IsPlayerDead = deadLookup.IsComponentEnabled(playerEntity),
      //玩家是否有无敌组件 以及玩家的无敌状态是否仍然持续着
      IsPlayerInvulnerable = invulnerabilityLookup.HasComponent(playerEntity) &&
                             invulnerabilityLookup[playerEntity].RemainingTime > 0f,
      };
     state.Dependency = moveToPlayerJob.ScheduleParallel(state.Dependency);
  }
}
[UpdateInGroup(typeof(PhysicsSystemGroup))]
[UpdateAfter(typeof(PhysicsSimulationGroup))]
[UpdateBefore(typeof(AfterPhysicsSystemGroup))]
[BurstCompile]
public partial struct EnemyAttackSystem : ISystem
{
  public void OnCreate(ref SystemState state)
  {
    state.RequireForUpdate<SimulationSingleton>();
  }
  [BurstCompile]
  public void OnUpdate(ref SystemState state)
  {
    var elapsedTime = SystemAPI.Time.ElapsedTime;
    foreach (var (expirationTimestamp, cooldownEnabled) in
     SystemAPI.Query<EnemyCooldownExpirationTimestamp,EnabledRefRW<EnemyCooldownExpirationTimestamp>>())
    {
      //过期时间戳仍然大于当前时间戳 说明仍然处于冷却
      if(expirationTimestamp.Value > elapsedTime)
      {
        continue;
      }
      //如果过期时间戳小于等于当前时间戳 说明冷却时间已过 可以攻击
      cooldownEnabled.ValueRW = false;
    }
    //创建攻击Job
    var attackJob = new EnemyAttackJob
    {
      PlayerLookup = SystemAPI.GetComponentLookup<PlayerTag>(),
      EnemyAttackDataLookup = SystemAPI.GetComponentLookup<EnemyAttackData>(),
      CooldownLookup = SystemAPI.GetComponentLookup<EnemyCooldownExpirationTimestamp>(),
      DeadLookup = SystemAPI.GetComponentLookup<CharacterDead>(),
      InvulnerabilityLookup = SystemAPI.GetComponentLookup<PlayerInvulnerabilityState>(true),
      DamageThisFrameLookup = SystemAPI.GetBufferLookup<DamageThisFrame>(),
      ElapsedTime = elapsedTime,
    };
    //获取模拟单例
    var simulationSingleton = SystemAPI.GetSingleton<SimulationSingleton>();
    state.Dependency = attackJob.Schedule(simulationSingleton,state.Dependency);
  }
}
#endregion
#region Job阶段
// 敌人移动追踪玩家Job 且敌人没有死亡状态时
[BurstCompile]
[WithAll(typeof(EnemyTag))]
[WithNone(typeof(CharacterDead), typeof(RangedEnemyData), typeof(SinglePlayerAStarMeleeTag))]
public partial struct EnemyMoveToPlayerJob : IJobEntity
{
  // 旧的直线移动 Job 特意排除 A* 标记，避免两个系统同帧争抢移动方向。
  public float3 PlayerPosition;
  
  public bool IsPlayerDead;
  public bool IsPlayerInvulnerable;
  public void Execute(ref CharacterMoveDirection moveDirection,in LocalTransform transform)
  {
    //玩家如果没死就追着玩家打 如果已死直接返回 按着最后前进方向前进
    if (IsPlayerDead)
    {
      return;
    }
    
    //即使玩家无敌也仍然先追踪玩家
    // if (IsPlayerInvulnerable)
    // {
    //   moveDirection.Value = float3.zero;
    //   return;
    // }

    //获得指向玩家的方向向量
    var vectorToPlayer = PlayerPosition - transform.Position;
   // 投影到地面 XZ 平面，并安全归一化。
var groundDirection = math.normalizesafe(new float2(vectorToPlayer.x, vectorToPlayer.z));

// CharacterMoveSystem 会把 Value.y 映射为世界 Z。
moveDirection.Value =new float3(groundDirection.x, groundDirection.y, 0f);
  }
}


[BurstCompile]
public struct EnemyAttackJob : ICollisionEventsJob
{
  //查找到玩家
  [ReadOnly] public ComponentLookup<PlayerTag> PlayerLookup;
  //查找到敌人攻击组件 为了能够获取到攻击数据
  [ReadOnly] public ComponentLookup<EnemyAttackData> EnemyAttackDataLookup;
  //查找冷却时间 组件 不使用ReadOnly是因为 我们在敌人攻击后要重置他这个冷却时间
  public ComponentLookup<EnemyCooldownExpirationTimestamp> CooldownLookup;
  public ComponentLookup<CharacterDead> DeadLookup;

  //查找玩家无敌状态组件
  [ReadOnly] public ComponentLookup<PlayerInvulnerabilityState> InvulnerabilityLookup;
  //查找伤害缓冲区
  public BufferLookup<DamageThisFrame> DamageThisFrameLookup;
  public double ElapsedTime;
  public void Execute(CollisionEvent collisionEvent)
  {
    Entity playerEntity;
    Entity enemyEntity;
    if (PlayerLookup.HasComponent(collisionEvent.EntityA) && EnemyAttackDataLookup.HasComponent(collisionEvent.EntityB))
    {
      playerEntity = collisionEvent.EntityA;
      enemyEntity = collisionEvent.EntityB;
    }else if(PlayerLookup.HasComponent(collisionEvent.EntityB) && EnemyAttackDataLookup.HasComponent(collisionEvent.EntityA))
    {
      playerEntity = collisionEvent.EntityB;
      enemyEntity = collisionEvent.EntityA;
    }
    else
    {
      return;
    }
    //如果敌人正在冷却 则直接返回
    if (!CooldownLookup.HasComponent(enemyEntity) || !DamageThisFrameLookup.HasBuffer(playerEntity))
    {
      return;
    }

    if (CooldownLookup.IsComponentEnabled(enemyEntity))return;
    //如果玩家已经被标记为死亡 也不攻击
    if (DeadLookup.HasComponent(playerEntity) && DeadLookup.IsComponentEnabled(playerEntity))
    {
      return;
    }

    // 复活无敌期间不处理接触攻击，避免无敌结束前积累攻击结果。 玩家无敌期间不发动攻击
    if (InvulnerabilityLookup.HasComponent(playerEntity) &&
        InvulnerabilityLookup[playerEntity].RemainingTime > 0f)
    {
      return;
    }

    //如果敌人不处于冷却 发动攻击
     var attackData = EnemyAttackDataLookup[enemyEntity];
     //攻击发动后重置冷却时间 冷却组件启用
     CooldownLookup[enemyEntity] = new EnemyCooldownExpirationTimestamp{Value = ElapsedTime + attackData.CoolDownTime};
     CooldownLookup.SetComponentEnabled(enemyEntity, true);

     //将伤害写入伤害缓冲区 写入玩家身上的伤害缓冲区DamageThisFrameLookup[playerEntity]; 很奇怪的写法但要理解
     //获取玩家身上的伤害缓冲区
     var playerDamageBuffer = DamageThisFrameLookup[playerEntity];
     playerDamageBuffer.Add(new DamageThisFrame
     {
       Value = attackData.attackDamageValue,
     });

  }
}
#endregion
