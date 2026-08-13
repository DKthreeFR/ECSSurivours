using Unity.Entities;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Mathematics;
using Unity.Collections;
using Unity.Transforms;
using UnityEngine.SocialPlatforms;
using Unity.Physics;
using Unity.Physics.Extensions;
using Unity.VisualScripting;

#region  组件
public struct PlayerTag : IComponentData{}
public struct CameraTarget : IComponentData
{
  public UnityObjectRef<Transform> CameraTransform;
}
public struct InitializeCameraTargetTag : IComponentData{}
#region 玩家攻击组件相关
public struct PlayerAttackData : IComponentData
{
  //玩家子弹实体引用 也许后续应该考虑设计成数组因为有多个子弹形势 后续要通过这个创建实体
  //应该考虑新建一个类让每个字段预制体有自己的冷却时间
  public Entity AttackBulletPrefab;
  public float CoolDownTime;
  //玩家攻击的检测范围
  public float3 DetectionSize;

  //碰撞过滤字段
  public CollisionFilter CollisionFilter;
}
public struct PlayerCooldownExpirationTimestamp : IComponentData
{
  public float Value;
}
//玩家复活状态组件
public struct PlayerRespawnState : IComponentData
{
  public float Timer;
  public float Delay;
  public float3 RespawnPosition;
}
// 玩家复活后的临时无敌状态。剩余时间归零后才恢复物理碰撞。//无敌状态组件
public struct PlayerInvulnerabilityState : IComponentData
{
  public float RemainingTime;
  public float Duration;
}
#endregion
#endregion
#region Baker阶段
public class PlayerAuthoring :MonoBehaviour
{
  //玩家攻击的子弹预制体
  public GameObject AttackBulletPrefab;
  public float CoolDownTime;
  //玩家攻击的检测范围 可配置字段
  public float DetectionSize;
  [Header("复活无敌时间")]
  public float RespawnInvulnerabilityDuration = 2f;
  private class Baker :Baker<PlayerAuthoring>
  {
    public override void Bake(PlayerAuthoring authoring)
    {
      //创建实体 
      // 获取当前 PlayerAuthoring 所在 GameObject 烘焙后对应的 ECS 主实体，并声明它的 Transform 会在运行时动态变化。
      var entity = GetEntity(TransformUsageFlags.Dynamic);
      //添加组件
      AddComponent<PlayerTag>(entity);
      AddComponent<PlayerExperience>(entity);
      AddComponent<InitializeCameraTargetTag>(entity);
      AddComponent<CameraTarget>(entity);

      //获取敌人层的LayerMask
      var enemyLayer = LayerMask.NameToLayer("Enemy");
      var enemyLayerMask = (uint)math.pow(2,enemyLayer);
      //创建碰撞过滤字段
      var attackCollisionFilter = new CollisionFilter
      {
        BelongsTo = uint.MaxValue,
        CollidesWith = enemyLayerMask,
      };

      //玩家添加攻击组件
      AddComponent<PlayerAttackData>(entity,
      new PlayerAttackData
      {
        //这样就会把GameObject转换为Entity 并且声明它的 Transform 会在运行时动态变化。 详细可以问问AI
        AttackBulletPrefab = GetEntity(authoring.AttackBulletPrefab,TransformUsageFlags.Dynamic),
        CoolDownTime = authoring.CoolDownTime,
        DetectionSize = new float3(authoring.DetectionSize),
        CollisionFilter = attackCollisionFilter,
      }
      );
      AddComponent<PlayerCooldownExpirationTimestamp>(entity);
      AddComponent(entity, new PlayerRespawnState
      {
        Timer = 0f,
        Delay = 3f,
        RespawnPosition = authoring.transform.position,
      });
      AddComponent(entity, new PlayerInvulnerabilityState
      {
        RemainingTime = 0f,
        Duration = math.max(0f, authoring.RespawnInvulnerabilityDuration),
      });
    }
  }
}
#endregion
#region  系统
//把场景中的相机目标 Transform 绑定给玩家实体”，而且只绑定一次。
// 等待玩家实体需要初始化相机目标
  // -> 确认场景中的 CameraTargetSingleton 已经存在
  // -> 获取它的 Transform
  // -> 写入玩家实体的 CameraTarget 组件
  // -> 移除初始化标记
[UpdateInGroup(typeof(InitializationSystemGroup))]
public partial struct CametaInitializationSystem : ISystem
{
  public void OnCreate(ref SystemState state)
  {
    //这表示该系统中的OnUpdate仅在挂载了InitializeCameraTargetTag组件的实体身上运行
    //系统只有在世界中存在 InitializeCameraTargetTag 时才会执行 OnUpdate。
    state.RequireForUpdate<InitializeCameraTargetTag>();
  }
  public void OnUpdate(ref SystemState state)
  {
    //确保这个单例存在再往下执行
    if(CameraTargetSingleton.Instance== null)return;
    var cameraTargetTransform = CameraTargetSingleton.Instance.transform;
     
    var ecb = new EntityCommandBuffer(state.WorldUpdateAllocator);
    //WithEntityAccess()：额外取得实体本身，方便后续移除组件。
    foreach(var (cameraTarget,entity)in SystemAPI.Query<RefRW<CameraTarget>>().WithAll<InitializeCameraTargetTag, PlayerTag>()
    .WithEntityAccess())
    {
      // 将CameraTargetSingleTon的坐标写入玩家CameraTarget实体组件中
      //玩家的CameraTarget实体组件就有了对摄像机Transform的引用
      //把场景中的目标 Transform 写入玩家的 CameraTarget 组件。后续相机跟随系统可以读取它，令 Cinemachine 或主相机跟随该目标。  
      cameraTarget.ValueRW.CameraTransform = cameraTargetTransform;
      // 移除初始化标记，表示这个玩家已完成相机目标绑定。
      ecb.RemoveComponent<InitializeCameraTargetTag>(entity);
    }
    // 真正执行前面记录的移除操作。
    ecb.Playback(state.EntityManager);

  }
}
//在Transform变化之后更新
[UpdateInGroup(typeof(PresentationSystemGroup))]
public partial struct MoveCameraSystem : ISystem
{
  public void OnUpdate(ref SystemState state)
  {
    //找到玩家身上 并且已经初始化完成的相机目标
    foreach(var (transform,cameraTarget) in SystemAPI.Query<LocalToWorld, CameraTarget>().WithAll<PlayerTag>()
    .WithNone<InitializeCameraTargetTag>())
    {
      //让摄像机跟随玩家位置移动
      cameraTarget.CameraTransform.Value.position = transform.Position;
    }
  }
}
public partial class PlayerInputSystem: SystemBase
{
  private PlayerInputAction _input;

  protected override void OnCreate()
  {
    _input = new PlayerInputAction();
    _input.Enable();
  }
  protected override void OnUpdate()
  {
    var currentInput = (float2)_input.PlayerInput.Move.ReadValue<Vector2>();
    foreach(var direction in SystemAPI.Query<RefRW<CharacterMoveDirection>>().WithAll<PlayerTag>())
    {
      direction.ValueRW.Value = math.float3(currentInput,0);
    }
    
  }
}
//攻击系统
public partial struct PlayerAttackSystem : ISystem
{
  public void OnUpdate(ref SystemState state)
  {
    var elapsedTime = SystemAPI.Time.ElapsedTime;

     // 2. 获取实体命令缓冲系统 (ECB) 的单例  延迟一帧创建
        // 在 ECS 中，不能直接在 Job 或并行查询中修改世界结构（如创建/销毁实体）。
        // 必须通过 ECB 系统创建一个缓冲区，将“创建实体”的命令记录下来，稍后由主线程统一执行。
        // 这里使用的是 BeginInitializationEntityCommandBufferSystem，意味着这些命令会在下一帧初始化阶段执行。
    var ecbSystem = SystemAPI.GetSingleton<BeginInitializationEntityCommandBufferSystem.Singleton>();
    var ecb = ecbSystem.CreateCommandBuffer(state.WorldUnmanaged);

    var physicsWorldSingleton = SystemAPI.GetSingleton<PhysicsWorldSingleton>();

    //玩家如果没有死就发动攻击
    foreach(var (expriationTimestamp,attackData,transform) in 
    SystemAPI.Query<RefRW<PlayerCooldownExpirationTimestamp>, PlayerAttackData, LocalTransform>()
      .WithNone<CharacterDead>())
    {
      //处于冷却就继续不执行下面的内容
      if(expriationTimestamp.ValueRO.Value > elapsedTime)continue;

      var spawnPosition = transform.Position;
      #region 检测敌人
      //最小和最大攻击检测范围
      var minDetectPosition = spawnPosition - attackData.DetectionSize;
      var maxDetectPosition = spawnPosition + attackData.DetectionSize;

      //定义AABB碰撞检测范围及过滤
      var aabbInput = new OverlapAabbInput
      {
        Aabb = new Aabb
        {
          Min = minDetectPosition,
          Max = maxDetectPosition,
        },
        Filter = attackData.CollisionFilter,
      };
      var overlapHits = new NativeList<int>(state.WorldUpdateAllocator);
      //检测敌人
      if(!physicsWorldSingleton.OverlapAabb(aabbInput, ref overlapHits))
      {
        continue;
      }
      var maxDistancSq = float.MaxValue;
      var closestEntity = float3.zero;
      foreach(var overlapHit in overlapHits)
      {
        //获得敌人在物理世界的位置
        var curEnemyPosition = physicsWorldSingleton.Bodies[overlapHit].WorldFromBody.pos;
        var distanceToPlayerSq = math.distancesq(curEnemyPosition, spawnPosition);
        if(distanceToPlayerSq < maxDistancSq)
        {
          maxDistancSq = distanceToPlayerSq;
          closestEntity = curEnemyPosition;
        }
      }
      //获得指向最近敌人的方向向量
      var vectorToClosestEnemy = closestEntity - spawnPosition;
      //获得指向最近敌人的角度 atan2的cost挺重的 建议不要大量使用
     // 子弹只在地面 XZ 平面朝向敌人。
var bulletDirection = math.normalizesafe(new float3(vectorToClosestEnemy.x,0f,vectorToClosestEnemy.z));
     var spawnOrientation = quaternion.LookRotationSafe(bulletDirection,math.up());
      #endregion
      //注意这仍然只是一个缓冲区指令只是把我要创建这个实体的命令放入缓冲区
      var newAttack = ecb.Instantiate(attackData.AttackBulletPrefab);
      // 8. 记录“设置组件”命令
            // 紧接着上一条命令，设置刚刚创建的那个新实体 (newAttack) 的位置。
            // LocalTransform.FromPosition(spawnPosition) 创建了一个只在指定位置、无旋转缩放的变换数据。
      var bulletTransform =SystemAPI.GetComponent<LocalTransform>(attackData.AttackBulletPrefab);
      //子弹在玩家处生成 并面向最近的敌人
      bulletTransform.Position = spawnPosition;
      bulletTransform.Rotation = spawnOrientation;   // 让子弹面向最近敌人

      
      ecb.SetComponent(newAttack, bulletTransform);

      //攻击发动后重置冷却时间 冷却组件启用
      expriationTimestamp.ValueRW.Value = (float)(elapsedTime + attackData.CoolDownTime);


    }
  }
}

//复活系统 包含 处理死亡后几秒复活 以及 复活后无敌时间内的逻辑
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(ProcessDamageThisFrameSystem))]
public partial struct PlayerRespawnSystem : ISystem
{

  //创建一个临时碰撞体 复活无敌期间使用 不与怪物发生碰撞 但是其他逻辑正常
  private static PhysicsCollider CreateInvulnerabilityCollider(CharacterCollisionState collisionState, Entity entity, EntityCommandBuffer ecb)
  {
    var collider = collisionState.Collider;
    collider.MakeUnique(entity, ecb);

    var enemyLayer = LayerMask.NameToLayer("Enemy");
    var enemyLayerMask = (uint)math.pow(2, enemyLayer);
    var filter = collider.Value.Value.GetCollisionFilter();
    filter.CollidesWith &= ~enemyLayerMask;
    collider.Value.Value.SetCollisionFilter(filter);
    return collider;
  }

  public void OnUpdate(ref SystemState state)
  {
    var deltaTime = SystemAPI.Time.DeltaTime;
    var endSimulation = SystemAPI.GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>();
    var ecb = endSimulation.CreateCommandBuffer(state.WorldUnmanaged);
    var invulnerabilityLookup = SystemAPI.GetComponentLookup<PlayerInvulnerabilityState>();
    var deadLookup = SystemAPI.GetComponentLookup<CharacterDead>();
    foreach (var (respawn, hp, maxHp, transform, velocity, collisionState, entity) in
      SystemAPI.Query<RefRW<PlayerRespawnState>, RefRW<CharacterCurrentHp>, CharacterMaxHp, RefRW<LocalTransform>, RefRW<PhysicsVelocity>, RefRW<CharacterCollisionState>>()
        .WithAll<PlayerTag>()
        .WithPresent<CharacterDead>()
        .WithEntityAccess())
    {
      var invulnerability = invulnerabilityLookup[entity];
      var isDead = deadLookup.IsComponentEnabled(entity);
      //如果玩家没死 则继续不执行下面的内容
      //玩家没死也就是玩家活着 或者 复活了
      if (!isDead)
      {
        respawn.ValueRW.Timer = 0f;

        //如果玩家无敌时间还有那就继续减少
        if (invulnerability.RemainingTime > 0f)
        {
          invulnerability.RemainingTime = math.max(0f, invulnerability.RemainingTime - deltaTime);
          Debug.Log($"无敌时间剩余 {invulnerability.RemainingTime}");
          invulnerabilityLookup[entity] = invulnerability;
        }

        //无敌时间结束 恢复原始碰撞体
        if (invulnerability.RemainingTime <= 0f && collisionState.ValueRO.HasStoredCollider)
        {
          if (state.EntityManager.HasComponent<PhysicsCollider>(entity))
          {
            // 无敌期间的 Collider 只修改了 Enemy 层过滤，结束时直接恢复原始 Collider。
            //把死亡前存储的原始碰撞体重新加到玩家身上
          Debug.Log("无敌时间结束 恢复原始碰撞体");

            ecb.SetComponent(entity, collisionState.ValueRO.Collider);
          }
          else
          {
            ecb.AddComponent(entity, collisionState.ValueRO.Collider);
          }

          collisionState.ValueRW.HasStoredCollider = false;
        }

        continue;
      }

      respawn.ValueRW.Timer += deltaTime;
      velocity.ValueRW.Linear = float3.zero;
      velocity.ValueRW.Angular = float3.zero;

      //在小于复活时间前 则继续不执行下面的内容
      if (respawn.ValueRO.Timer < respawn.ValueRO.Delay)
      {
        continue;
      }

      //玩家复活
      transform.ValueRW.Position = respawn.ValueRO.RespawnPosition;
      hp.ValueRW.Value = maxHp.Value;
      respawn.ValueRW.Timer = 0f;

      //复活后重置无敌时间
      invulnerability = invulnerabilityLookup[entity];
      invulnerability.RemainingTime = math.max(0f, invulnerability.Duration);
      invulnerabilityLookup[entity] = invulnerability;

      // 复活立即恢复临时碰撞体，保留地面碰撞，只屏蔽 Enemy Layer。
      if (collisionState.ValueRO.HasStoredCollider &&
          !state.EntityManager.HasComponent<PhysicsCollider>(entity))
      {
        if (invulnerability.RemainingTime > 0f)
        {
          ecb.AddComponent(entity, CreateInvulnerabilityCollider(collisionState.ValueRO, entity, ecb));
        }
        else
        {
          ecb.AddComponent(entity, collisionState.ValueRO.Collider);
          collisionState.ValueRW.HasStoredCollider = false;
        }
      }

      SystemAPI.SetComponentEnabled<CharacterDeathHandled>(entity, false);
      deadLookup.SetComponentEnabled(entity, false);
    }
  }
}
#endregion
