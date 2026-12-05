using Unity.Entities;
using Unity.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Mathematics;
using Unity.Transforms;
using Unity.Physics;
using Unity.Physics.Extensions;

#region  组件
public struct PlayerTag : IComponentData{}

// 本地玩家的结算输入状态；运行时生成时添加，不改变 PlayerCore 的烘焙结构。
public struct PlayerSettlementInputState : IComponentData
{
  public bool IsLocked;
}

public static class PlayerSettlementInputUtility
{
  public static bool IsMenuOpen(EntityManager manager, Entity player)
  {
#if FANTASY_UNITY
    var network = FantasyNetworkManager.Instance;
    if (network != null && network.RoomId != 0 && network.RoomState == 2)
      return network.IsSettlementInputLocked;
#endif
    if (manager.HasComponent<PlayerUpgradeChoiceState>(player) &&
        manager.GetComponentData<PlayerUpgradeChoiceState>(player).IsWaitingForSelection)
      return true;
    if (!manager.HasComponent<PlayerShopState>(player)) return false;
    var shop = manager.GetComponentData<PlayerShopState>(player);
    return shop.IsOpen || shop.IsReadyToContinue;
  }

  public static bool IsLocked(EntityManager manager, Entity player) =>
    IsMenuOpen(manager, player) ||
    (manager.HasComponent<PlayerSettlementInputState>(player) &&
     manager.GetComponentData<PlayerSettlementInputState>(player).IsLocked);
}

// 玩家当前拥有的金币数量。
// 金币属于玩家核心运行时属性，由 PlayerAuthoring 初始化，后续金币系统负责修改。
public struct PlayerGold : IComponentData
{
  public int Value;
}

public struct CameraTarget : IComponentData
{
  public UnityObjectRef<Transform> CameraTransform;
}
public struct InitializeCameraTargetTag : IComponentData{}
#region 玩家武器配置
//玩家复活状态组件
public struct PlayerRespawnState : IComponentData
{
  public float Timer;
  public float Delay;
  public float3 RespawnPosition;
  // 本局剩余可用复活次数。每次成功复活后减一；0 时下一次死亡直接结束本局。
  public int RemainingRespawns;
}

// 可启用的本局失败标记。启用后玩家不再自动复活，由 RestartPanel 等待重新开始。
public struct PlayerGameOver : IComponentData, IEnableableComponent { }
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
  [Header("角色稳定 ID")]
  [Tooltip("用于联机协议的稳定标识，不要使用角色列表下标。")]
  public string CharacterId = "Player";
  [Header("角色名字")]
  public string PlayerName = "Player";
  [Header("角色图标")]
  public Sprite PlayerIcon;
  [Header("复活无敌时间")]
  public float RespawnInvulnerabilityDuration = 2f;
  [Header("本局最大复活次数（0 表示死亡后直接结束）")]
  [Min(0)] public int MaxRespawnCount = 3;
  [Header("玩家初始金币")]
  public int InitialGold = 0;
  [Header("武器配置总表（供卡牌配置校验和旧流程使用）")]
  public WeaponAndBulletSO WeaponAndBulletSO;
  [Header("玩家初始武器卡")]
  [Tooltip("从 Assets/SO/LevelUpCard/WeaponCard 拖入一张武器卡。Baker 会读取卡牌中的 WeaponDefinition 并生成对应的 ECS 武器组件。")]
  public UpgradeCardDefinition InitialWeaponCard;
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
      //金币属于玩家核心运行时属性，和玩家标签、经验一起在 PlayerAuthoring 中初始化。
      AddComponent(entity, new PlayerGold
      {
        Value = math.max(0, authoring.InitialGold),
      });
      AddComponent<InitializeCameraTargetTag>(entity);
      AddComponent<CameraTarget>(entity);
      BakeInitialWeapon(entity, authoring);
      AddComponent(entity, new PlayerRespawnState
      {
        Timer = 0f,
        Delay = 3f,
        RespawnPosition = authoring.transform.position,
        RemainingRespawns = math.max(0, authoring.MaxRespawnCount),
      });
      AddComponent<PlayerGameOver>(entity);
      SetComponentEnabled<PlayerGameOver>(entity, false);
      AddComponent(entity, new PlayerInvulnerabilityState
      {
        RemainingTime = 0f,
        Duration = math.max(0f, authoring.RespawnInvulnerabilityDuration),
      });
    }

    /// <summary>
    /// 根据 Inspector 中拖入的武器卡，烘焙玩家的初始 ECS 武器组件。
    /// 卡牌负责选择武器，卡牌引用的 WeaponDefinition 负责提供数值和子弹预制体。
    /// </summary>
    private void BakeInitialWeapon(Entity entity, PlayerAuthoring authoring)
    {
      var card = authoring.InitialWeaponCard;
      if (card == null)
      {
        Debug.LogWarning("PlayerAuthoring 未配置初始武器卡，玩家不会拥有初始武器。", authoring);
        return;
      }

      if (card.EffectType != UpgradeCardEffectType.Weapon || card.WeaponDefinition == null)
      {
        Debug.LogWarning(
          $"PlayerAuthoring 的初始卡 {card.name} 不是有效的武器卡，请检查 EffectType 和 WeaponDefinition。",
          authoring);
        return;
      }

      switch (card.WeaponDefinition)
      {
        case ShotgunWeaponDefinitionSO shotgun:
          BakeShotgunWeapon(entity, shotgun, authoring);
          break;
        case StraightBulletWeaponDefinitionSO straight:
          BakeStraightWeapon(entity, straight, authoring);
          break;
        case CircleBulletWeaponDefinitionSO circle:
          BakeCircleWeapon(entity, circle, authoring);
          break;
        case AreaBulletWeaponDefinitionSO area:
          BakeAreaWeapon(entity, area, authoring);
          break;
        default:
          Debug.LogWarning(
            $"PlayerAuthoring 的初始武器 {card.WeaponDefinition.name} 类型未实现，无法烘焙。",
            authoring);
          break;
      }
    }

    /// <summary>
    /// 将直线子弹武器卡的配置转换为 ECS 组件。
    /// </summary>
    private void BakeShotgunWeapon(
      Entity entity,
      ShotgunWeaponDefinitionSO definition,
      PlayerAuthoring authoring)
    {
      if (!TryGetEnemyCollisionFilter(out var collisionFilter, authoring) ||
          definition.BulletAuthoring == null)
      {
        Debug.LogWarning("霰弹枪缺少 Enemy Layer 或子弹预制体，无法烘焙。", authoring);
        return;
      }

      AddComponent(entity, new ShotgunWeapon
      {
        WeaponId = new FixedString64Bytes(definition.WeaponId ?? string.Empty),
        BulletPrefab = GetEntity(definition.BulletAuthoring.gameObject, TransformUsageFlags.Dynamic),
        CoolDownTime = math.max(0f, definition.WeaponCooldown),
        DetectionSize = new float3(math.max(0f, definition.WeaponDetectionSize)),
        BulletMoveSpeed = math.max(0f, definition.BulletMoveSpeed),
        BulletAttackDamage = math.max(0, definition.BulletAttackDamage),
        CollisionFilter = collisionFilter,
      });
      AddComponent<ShotgunWeaponCooldown>(entity);
    }

    private void BakeStraightWeapon(
      Entity entity,
      StraightBulletWeaponDefinitionSO definition,
      PlayerAuthoring authoring)
    {
      if (!TryGetEnemyCollisionFilter(out var collisionFilter, authoring) ||
          definition.BulletAuthoring == null)
      {
        Debug.LogWarning("直线武器缺少 Enemy Layer 或子弹预制体，无法烘焙。", authoring);
        return;
      }

      AddComponent(entity, new StraightBulletWeapon
      {
        WeaponId = new FixedString64Bytes(definition.WeaponId ?? string.Empty),
        BulletPrefab = GetEntity(definition.BulletAuthoring.gameObject, TransformUsageFlags.Dynamic),
        CoolDownTime = math.max(0f, definition.WeaponCooldown),
        DetectionSize = new float3(math.max(0f, definition.WeaponDetectionSize)),
        BulletMoveSpeed = math.max(0f, definition.BulletMoveSpeed),
        BulletAttackDamage = math.max(0, definition.BulletAttackDamage),
        CollisionFilter = collisionFilter,
      });
      AddComponent<StraightBulletWeaponCooldown>(entity);
    }

    /// <summary>
    /// 将环绕武器卡的配置转换为 ECS 组件。
    /// </summary>
    private void BakeCircleWeapon(
      Entity entity,
      CircleBulletWeaponDefinitionSO definition,
      PlayerAuthoring authoring)
    {
      if (definition.BulletAuthoring == null)
      {
        Debug.LogWarning("环绕武器缺少环绕物预制体，无法烘焙。", authoring);
        return;
      }

      AddComponent(entity, new CircleBulletWeapon
      {
        WeaponId = new FixedString64Bytes(definition.WeaponId ?? string.Empty),
        BulletPrefab = GetEntity(definition.BulletAuthoring.gameObject, TransformUsageFlags.Dynamic),
        AttackDamage = math.max(0, definition.BulletAttackDamage),
        RotationSpeed = math.max(0f, definition.WeaponRotationSpeed),
        OrbitDistance = math.max(0f, definition.WeaponOrbitDistance),
        OrbitCount = math.max(1, definition.WeaponOrbitCount),
      });
      AddBuffer<CircleBulletWeaponOrbitReference>(entity);
    }

    /// <summary>
    /// 将领域武器卡的配置转换为 ECS 组件。
    /// </summary>
    private void BakeAreaWeapon(
      Entity entity,
      AreaBulletWeaponDefinitionSO definition,
      PlayerAuthoring authoring)
    {
      if (!TryGetEnemyCollisionFilter(out var collisionFilter, authoring) ||
          definition.BulletAuthoring == null)
      {
        Debug.LogWarning("领域武器缺少 Enemy Layer 或领域预制体，无法烘焙。", authoring);
        return;
      }

      AddComponent(entity, new AreaBulletWeapon
      {
        WeaponId = new FixedString64Bytes(definition.WeaponId ?? string.Empty),
        AreaPrefab = GetEntity(definition.BulletAuthoring.gameObject, TransformUsageFlags.Dynamic),
        AttackDamage = math.max(0, definition.AttackDamage),
        AttackCooldown = math.max(0.01f, definition.AttackCooldown),
        AttackRange = math.max(0f, definition.AttackRange),
        CollisionFilter = collisionFilter,
      });
      AddComponent(entity, new AreaBulletWeaponReference
      {
        AreaEntity = Entity.Null,
      });
      AddComponent<AreaBulletWeaponCooldown>(entity);
    }

    /// <summary>
    /// 创建武器攻击敌人所需的碰撞过滤器。
    /// </summary>
    private static bool TryGetEnemyCollisionFilter(
      out CollisionFilter collisionFilter,
      PlayerAuthoring authoring)
    {
      var enemyLayer = LayerMask.NameToLayer("Enemy");
      if (enemyLayer < 0)
      {
        collisionFilter = default;
        Debug.LogWarning("项目中不存在 Enemy Layer，无法烘焙初始武器。", authoring);
        return false;
      }

      collisionFilter = new CollisionFilter
      {
        BelongsTo = uint.MaxValue,
        CollidesWith = (uint)math.pow(2, enemyLayer),
      };
      return true;
    }
  }
  public void AddDefaultWeapon(string weaponName)
  {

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
      // 场景重载期间旧玩家可能还存在，但它引用的 CameraTarget 已经被销毁。
      // 等待新场景目标重新绑定，避免访问失效的 UnityObjectRef。
      if (!cameraTarget.CameraTransform.IsValid())
      {
        continue;
      }

      //让摄像机跟随玩家位置移动
      cameraTarget.CameraTransform.Value.position = transform.Position;
    }
  }
}
[UpdateBefore(typeof(CharacterMoveSystem))]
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
#if FANTASY_UNITY
    var network = FantasyNetworkManager.Instance;
    var isNetworkGame = network != null && network.RoomId != 0 && network.RoomState == 2;
#else
    const bool isNetworkGame = false;
#endif
    var isWaveEnded = !isNetworkGame &&
      SystemAPI.TryGetSingleton<EnemyWaveState>(out var wave) && wave.IsWaveEnded;
    foreach(var (direction, velocity, settlement, entity) in
      SystemAPI.Query<RefRW<CharacterMoveDirection>, RefRW<PhysicsVelocity>, RefRW<PlayerSettlementInputState>>()
        .WithAll<PlayerTag>().WithEntityAccess())
    {
      // 升级切换到商店期间保持锁定，只有新一波开始才允许重新移动。
      var locked = PlayerSettlementInputUtility.IsMenuOpen(EntityManager, entity) ||
        (!isNetworkGame && settlement.ValueRO.IsLocked && isWaveEnded);
      settlement.ValueRW.IsLocked = locked;
      direction.ValueRW.Value = locked ? float3.zero : math.float3(currentInput,0);
      if (locked)
      {
        velocity.ValueRW.Linear = float3.zero;
        velocity.ValueRW.Angular = float3.zero;
      }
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
    var gameOverLookup = SystemAPI.GetComponentLookup<PlayerGameOver>();
    foreach (var (respawn, hp, maxHp, transform, velocity, collisionState, entity) in
      SystemAPI.Query<RefRW<PlayerRespawnState>, RefRW<CharacterCurrentHp>, CharacterMaxHp, RefRW<LocalTransform>, RefRW<PhysicsVelocity>, RefRW<CharacterCollisionState>>()
        .WithAll<PlayerTag>()
        // 联机玩家的死亡由服务端决定，不能让本地复活计时器擅自复活。
        .WithNone<NetworkRoomPlayer>()
        .WithPresent<CharacterDead>()
        .WithEntityAccess())
    {
      var invulnerability = invulnerabilityLookup[entity];
      var isDead = deadLookup.IsComponentEnabled(entity);
      // 本局已经失败时，保持死亡状态，不再累计复活计时或恢复碰撞体。
      if (gameOverLookup.IsComponentEnabled(entity))
      {
        velocity.ValueRW.Linear = float3.zero;
        velocity.ValueRW.Angular = float3.zero;
        continue;
      }
      //如果玩家没死 则继续不执行下面的内容
      //玩家没死也就是玩家活着 或者 复活了
      if (!isDead)
      {
        respawn.ValueRW.Timer = 0f;

        //如果玩家无敌时间还有那就继续减少
        if (invulnerability.RemainingTime > 0f)
        {
          invulnerability.RemainingTime = math.max(0f, invulnerability.RemainingTime - deltaTime);
          invulnerabilityLookup[entity] = invulnerability;
        }

        //无敌时间结束 恢复原始碰撞体
        if (invulnerability.RemainingTime <= 0f && collisionState.ValueRO.HasStoredCollider)
        {
          if (state.EntityManager.HasComponent<PhysicsCollider>(entity))
          {
            // 无敌期间的 Collider 只修改了 Enemy 层过滤，结束时直接恢复原始 Collider。
            //把死亡前存储的原始碰撞体重新加到玩家身上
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

      // 剩余复活次数为 0 时，本次死亡直接结束本局。
      // 例如最大复活次数配置为 0，第一次死亡就会进入 RestartPanel。
      if (respawn.ValueRO.RemainingRespawns <= 0)
      {
        respawn.ValueRW.Timer = 0f;
        gameOverLookup.SetComponentEnabled(entity, true);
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
      // 只有真正完成一次复活后才消耗次数，避免死亡等待阶段提前扣除。
      respawn.ValueRW.RemainingRespawns--;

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
