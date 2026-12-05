using UnityEngine;
using Unity.Entities;
using Unity.Rendering;
using Unity.Mathematics;
using Unity.Transforms;
using Unity.Physics;
using Unity.Burst;
using Unity.Physics.Systems;

//该脚本将用于给玩家或怪物加上ECS组件

#region 组件
public struct InitializeCharacterFlag : IComponentData,IEnableableComponent{} 
//角色移动方向组件
public struct CharacterMoveDirection : IComponentData
{
  //移动方向 一个XVlaue 一个YValue
  public float3 Value;
}
//角色移动速度组件
public struct CharacterMoveSpeed : IComponentData
{
  public float Value;
}
public struct CharacterRotationSharpness : IComponentData
{
  public float Value;
}
//最大生命值组件
public struct CharacterMaxHp : IComponentData
{
  public float Value;
}
//当前生命值组件
public struct CharacterCurrentHp : IComponentData
{
  public float Value;
}
//玩家和敌人共用的死亡标记组件 启动改组件时表示该角色死亡
public struct CharacterDead : IComponentData, IEnableableComponent { }
//玩家和敌人共用的死亡处理组件 启动改组件时表示该角色开启死亡处理 
public struct CharacterDeathHandled : IComponentData, IEnableableComponent { }
//角色碰撞组件状态相关 主要用于玩家死亡时暂时禁用碰撞组件 确保玩家不会与尸体碰撞
public struct CharacterCollisionState : IComponentData
{
  public PhysicsCollider Collider;
  public bool HasStoredCollider;
}

//TODO 角色死亡 消融相关
//通过这个特性绑定到ShaderGraph中_DissolveAmount属性
[MaterialProperty("_DissolveAmount")]
public struct CharacterDissolveAmount : IComponentData
{
  public float Value;
}
public struct CharacterDissolveState : IComponentData
{
  public float Timer;
  public float Duration;
}
public struct CharacterDissolveOwner : IComponentData
{
  public Entity Owner;
}
//受伤害组件 伤害缓冲区 表示“一个实体可以拥有一组同类型的数据”，也就是 ECS 的动态缓冲区组件。
//某个实体可以在同一帧收到多次伤害，每一次伤害都往它的 DamageThisFrame 缓冲区追加一条记录。
public struct DamageThisFrame : IBufferElementData
{
  public float Value;
}
#endregion
#region Baker阶段
public class CharacterAuthoring : MonoBehaviour
{
  //定义移动速度
  public float moveSpeed = 5f;
  public float rotationSharpness = 8f;
  //最大生命值
  public float maxHp = 100f;

  [Header("消融所需时间")][SerializeField]private float dissolveDuration = 0.8f;
  private class Baker :Baker<CharacterAuthoring>
  {
    public override void Bake(CharacterAuthoring authoring)
    {
      //创建实体 
      // 获取当前 CharacterAuthoring 所在 GameObject 烘焙后对应的 ECS 主实体，并声明它的 Transform 会在运行时动态变化。
      var entity = GetEntity(TransformUsageFlags.Dynamic);
      //添加初始化组件
      AddComponent<InitializeCharacterFlag>(entity);
      //添加组件
      //添加移动方向组件 将有我们后续动态输入变化 所以我们只添加给他
      AddComponent<CharacterMoveDirection>(entity);
      //添加移动速度组件 设置一个初始移动速度值
      AddComponent<CharacterMoveSpeed>(entity, new CharacterMoveSpeed { Value = authoring.moveSpeed });
      AddComponent<CharacterRotationSharpness>(entity, new CharacterRotationSharpness { Value = authoring.rotationSharpness });
      //添加最大生命值组件
      AddComponent<CharacterMaxHp>(entity, new CharacterMaxHp { Value = authoring.maxHp });
      //添加当前生命值组件
      AddComponent<CharacterCurrentHp>(entity, new CharacterCurrentHp { Value = authoring.maxHp });
      AddComponent<CharacterDead>(entity);
      SetComponentEnabled<CharacterDead>(entity, false);

      //添加死亡处理组件
      AddComponent<CharacterDeathHandled>(entity);
      SetComponentEnabled<CharacterDeathHandled>(entity, false);
      //添加碰撞组件状态相关组件
      AddComponent<CharacterCollisionState>(entity);
      AddComponent(entity, new CharacterDissolveAmount { Value = 0f });
      AddComponent(entity, new CharacterDissolveState { Timer = 0f, Duration = authoring.dissolveDuration });
      AddComponent<CharacterHitFlashState>(entity);
      AddComponent(entity, new CharacterHitFlashAmount { Value = 0f });

      //TODO 如果有子实体 也给子实体加上这个消融(前提是子实体用的也是同样的Shader材质) 使用CharacterDissolveChildInitializationSystem系统实现

      //添加伤害缓冲区
      AddBuffer<DamageThisFrame>(entity);

      // 所有角色统一携带 A* 状态；只有同时带 EnemyTag 和 A* 标记的敌人才会被寻路系统处理。
      // 玩家虽然也有这些组件，但不会满足 A* 查询，不会改变玩家原有移动逻辑。
      AddComponent<SinglePlayerAStarAgent>(entity);
      AddBuffer<SinglePlayerAStarPathNode>(entity);

      //添加销毁组件 并一开始设置为false 生命归0时将其启用并销毁
      AddComponent<DestroyEntityFlag>(entity);
      SetComponentEnabled<DestroyEntityFlag>(entity, false);
    }
  }

 
}
  #endregion
 #region System阶段
 //指定它在 ECS 的初始化阶段运行
 [UpdateInGroup(typeof(InitializationSystemGroup))]
 //初始化System
//  锁住角色的物理旋转 标记该角色已经初始化
 [BurstCompile]
 public partial struct CharacterInitializationSystem : ISystem
{
  // 每次 ECS 初始化阶段运行
  // -> 找到有 PhysicsMass 且仍需要初始化的角色
  // -> 禁止这些角色发生物理旋转 防止碰撞造成角色运动偏移
  // -> 关闭初始化标记
  // -> 以后跳过该角色
  [BurstCompile]
  public void OnUpdate(ref SystemState state)
  {
    foreach(var (mass,shouldInitialize) in SystemAPI.Query<RefRW<PhysicsMass>,EnabledRefRW<InitializeCharacterFlag>>())
    {
      mass.ValueRW.InverseInertia =float3.zero;
      // 关闭初始化标记。之后该实体不再匹配这个查询，所以不会每帧重复执行锁定操作。
      shouldInitialize.ValueRW = false;
    }
  }
}
  //需要加上partial关键字 MoveSystem
  [UpdateInGroup(typeof(SimulationSystemGroup))]
  [UpdateBefore(typeof(PhysicsSystemGroup))]
  [BurstCompile]
  public partial struct CharacterMoveSystem : ISystem
  { 
    [BurstCompile]
    //OnUpdate就像MonoBehaviour的Update生命周期
    public void OnUpdate(ref SystemState state)
    {
      var deltaTIme = SystemAPI.Time.DeltaTime;
      var settlementLookup = SystemAPI.GetComponentLookup<PlayerSettlementInputState>(true);
      //CharacterDead组件专用于表示角色死亡 拥有改组件且Enable时则表示死亡 不能再执行移动操作
      foreach(var (transform,velocity, moveDirection, moveSpeed, rotationSharpness, entity) in SystemAPI.Query<RefRW<LocalTransform>,RefRW<PhysicsVelocity>, CharacterMoveDirection, CharacterMoveSpeed, CharacterRotationSharpness>()
        .WithNone<CharacterDead>().WithEntityAccess())
      {
        if (settlementLookup.HasComponent(entity) && settlementLookup[entity].IsLocked)
        {
          velocity.ValueRW.Linear = float3.zero;
          velocity.ValueRW.Angular = float3.zero;
          continue;
        }

        //角色移动
        var moveStep3D = moveDirection.Value * moveSpeed.Value; 
        velocity.ValueRW.Linear = new float3(moveStep3D.x,0,moveStep3D.y);
        //角色旋转
        var moveDirection3D =new float3(moveDirection.Value.x, 0f, moveDirection.Value.y);

        if (math.lengthsq(moveDirection3D) > 0.0001f)
        {
          var targetRotation = quaternion.LookRotationSafe(math.normalizesafe(moveDirection3D), math.up());
          //插值实现旋转
          var interpolation = 1f - math.exp(-rotationSharpness.Value * deltaTIme);
          transform.ValueRW.Rotation = math.slerp(transform.ValueRO.Rotation, targetRotation, interpolation);
}
        
        
      }
    }
 
  }
  //处理本帧受到的所有伤害的组件
  [UpdateInGroup(typeof(SimulationSystemGroup))]
  [UpdateAfter(typeof(PhysicsSystemGroup))]
  [BurstCompile]
  public partial struct ProcessDamageThisFrameSystem : ISystem
  {
    [BurstCompile]
  public void OnUpdate(ref SystemState state)
  {
    // 飘字通过 Lookup 在主线程读取位置，Query 本身只同步血量和伤害 Buffer。
    // 先等待子弹移动等 Transform 写入，避免多弹丸命中时触发 Job 安全检查。
    state.EntityManager.CompleteDependencyBeforeRO<LocalTransform>();
    var playerTagLookup = SystemAPI.GetComponentLookup<PlayerTag>(true);
    var enemyTagLookup = SystemAPI.GetComponentLookup<EnemyTag>(true);
    var hitFlashLookup = SystemAPI.GetComponentLookup<CharacterHitFlashState>();
    var hasDamageNumbers = SystemAPI.TryGetSingletonBuffer<DamageNumberEvent>(out var damageNumbers);
    var transformLookup = SystemAPI.GetComponentLookup<LocalTransform>(true);
    //获取角色身上的无敌状态组件
    var invulnerabilityLookup = SystemAPI.GetComponentLookup<PlayerInvulnerabilityState>(true);

       // SystemAPI.Query<...> 用于筛选符合条件的实体（Entity）。
        // RefRW<CharacterCurrentHp>: 获取“当前生命值”组件的读写引用 (Read-Write)。
        // DynamicBuffer<DamageThisFrame>: 获取“本帧受到的伤害列表”缓冲区。
        // .WithPresent<DestroyEntityFlag>(): 仅筛选那些身上已经挂载了 DestroyEntityFlag 组件的实体。
        // .WithEntityAccess(): 允许在循环中访问当前实体的 Entity ID，以便后续操作该实体。
    foreach(var (currentHp, damageThisFrame, entity) in SystemAPI.Query<RefRW<CharacterCurrentHp>, DynamicBuffer<DamageThisFrame>>()
    .WithPresent<DestroyEntityFlag>().WithEntityAccess())
    {
      if (damageThisFrame.IsEmpty)
      {
        continue;
      }

      // 复活无敌期间仍然清空伤害缓冲，避免无敌结束后补算旧伤害
      //玩家复活且处于无敌期间不受伤害 清空收到的伤害。
      if (playerTagLookup.HasComponent(entity) &&
          invulnerabilityLookup.HasComponent(entity) &&
          invulnerabilityLookup[entity].RemainingTime > 0f)
      {
        damageThisFrame.Clear();
        continue;
      }

      var hpBeforeDamage = currentHp.ValueRO.Value;
      foreach(var damage in damageThisFrame)
      {
        currentHp.ValueRW.Value -= damage.Value;
        // 单机敌人的每次有效攻击各显示一次，包括同帧多次命中和超杀。
        if (hasDamageNumbers && hpBeforeDamage > 0f && damage.Value > 0f &&
            enemyTagLookup.HasComponent(entity) && transformLookup.HasComponent(entity))
        {
          damageNumbers.Add(new DamageNumberEvent
          {
            Value = damage.Value,
            Position = transformLookup[entity].Position
          });
        }
      }
      //本帧伤害处理完成后清除缓冲
      damageThisFrame.Clear();
      // 受击表现只由实际扣血触发；致死一击也先闪光，再开始消融。
      if (enemyTagLookup.HasComponent(entity) && hitFlashLookup.HasComponent(entity) &&
          hpBeforeDamage > 0f && currentHp.ValueRO.Value < hpBeforeDamage)
      {
        hitFlashLookup[entity] = new CharacterHitFlashState
        {
          RemainingTime = CharacterHitFlashSettings.DurationSeconds,
        };
      }
      if(currentHp.ValueRW.Value <= 0)
      {
        currentHp.ValueRW.Value = 0f;
        SystemAPI.SetComponentEnabled<CharacterDead>(entity, true);
      }

    }
  }
  }
  #endregion  
 
 
