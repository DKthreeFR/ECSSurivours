#if FANTASY_UNITY
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Scenes;
using Unity.Transforms;

/// <summary>
/// 网络武器显示实体共用的 ECS 小工具。
/// 这些操作只处理组件结构，不包含武器业务逻辑。
/// </summary>
internal static class NetworkWeaponEcsUtility
{
    /// <summary>安全判断实体是否仍然存在，同时过滤 ECB 尚未落地的延迟实体。</summary>
    public static bool Exists(EntityManager entityManager, Entity entity)
    {
        return entity != Entity.Null && entity.Index >= 0 && entityManager.Exists(entity);
    }

    /// <summary>组件存在时移除，不存在时什么也不做。</summary>
    public static void Remove<T>(EntityManager entityManager, Entity entity)
        where T : unmanaged, IComponentData
    {
        if (entityManager.HasComponent<T>(entity))
        {
            entityManager.RemoveComponent<T>(entity);
        }
    }

    /// <summary>组件存在时覆盖数据，不存在时添加数据。</summary>
    public static void SetOrAdd<T>(EntityManager entityManager, Entity entity, T value)
        where T : unmanaged, IComponentData
    {
        if (entityManager.HasComponent<T>(entity))
        {
            entityManager.SetComponentData(entity, value);
        }
        else
        {
            entityManager.AddComponentData(entity, value);
        }
    }
}

/// <summary>
/// 本地武器系统写入的一次开火意图。
/// ECS 只保存纯数值；Fantasy Session 由 MonoBehaviour 发送器读取。
/// </summary>
public struct NetworkWeaponFireIntent : IBufferElementData
{
    public FixedString64Bytes WeaponId;
    public float2 Direction;
}

/// <summary>
/// 网络层复制到 ECS 的服务端开火事件。
/// 它只用于创建远端视觉子弹，不参与本地伤害计算。
/// </summary>
public struct NetworkRemoteWeaponFire : IBufferElementData
{
    public long RoomPlayerId;
    public FixedString64Bytes WeaponId;
    public float3 Position;
    public float2 Direction;
}

/// <summary>
/// 远端视觉子弹的生命周期。
/// 它没有 PhysicsCollider，不参与伤害；命中敌人的销毁由网络专用检测系统完成。
/// </summary>
public struct NetworkRemoteStraightBullet : IComponentData
{
    public float RemainingSeconds;
}

/// <summary>
/// 确保本地玩家拥有开火意图 Buffer。
/// 单机没有网络管理器时也可以存在这个空 Buffer，不会改变原有武器逻辑。
/// </summary>
[UpdateInGroup(typeof(SimulationSystemGroup), OrderFirst = true)]
public partial struct NetworkWeaponFireIntentSetupSystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        var ecb = new EntityCommandBuffer(state.WorldUpdateAllocator);
        foreach (var (_, playerEntity) in
                 SystemAPI.Query<RefRO<LocalPlayerTag>>().WithEntityAccess())
        {
            if (!state.EntityManager.HasBuffer<NetworkWeaponFireIntent>(playerEntity))
            {
                ecb.AddBuffer<NetworkWeaponFireIntent>(playerEntity);
            }
        }

        ecb.Playback(state.EntityManager);
    }
}

/// <summary>
/// 把服务端确认的直线开火事件实例化为本地视觉子弹。
/// 这些实体保留移动数据，但移除碰撞和销毁标记，不会参与本地伤害。
/// </summary>
[UpdateInGroup(typeof(SceneSystemGroup), OrderLast = true)]
[UpdateAfter(typeof(NetworkRemoteWeaponDisplaySystem))]
public partial struct NetworkRemoteWeaponFireDisplaySystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<PlayerSpawnRequest>();
    }

    public void OnUpdate(ref SystemState state)
    {
        var entityManager = state.EntityManager;
        if (!SystemAPI.TryGetSingletonEntity<NetworkRoomMembersState>(out var networkEntity) ||
            !SystemAPI.TryGetSingletonEntity<PlayerSpawnRequest>(out var spawnEntity) ||
            !entityManager.HasBuffer<NetworkRemoteWeaponFire>(networkEntity) ||
            !entityManager.HasBuffer<PlayerWeaponOption>(spawnEntity))
        {
            return;
        }

        // DynamicBuffer 句柄不能跨越 Instantiate/RemoveComponent 等结构变化继续使用。
        // 先复制并清空网络事件和武器配置，再进行实体创建，避免句柄失效。
        using var fires = new NativeList<NetworkRemoteWeaponFire>(Allocator.Temp);
        using var options = new NativeList<PlayerWeaponOption>(Allocator.Temp);
        using var pending = new NativeList<NetworkRemoteWeaponFire>(Allocator.Temp);

        var fireBuffer = entityManager.GetBuffer<NetworkRemoteWeaponFire>(networkEntity);
        for (var index = 0; index < fireBuffer.Length; index++)
        {
            fires.Add(fireBuffer[index]);
        }
        fireBuffer.Clear();

        var optionBuffer = entityManager.GetBuffer<PlayerWeaponOption>(spawnEntity);
        for (var index = 0; index < optionBuffer.Length; index++)
        {
            options.Add(optionBuffer[index]);
        }

        for (var index = 0; index < fires.Length; index++)
        {
            var fire = fires[index];
            if (!TryFindWeapon(options, fire.WeaponId, out var option))
            {
                // 角色/武器配置尚未加载时保留事件，下一帧继续尝试。
                pending.Add(fire);
                continue;
            }

            if ((option.Type != PlayerWeaponOptionType.Straight && option.Type != PlayerWeaponOptionType.Shotgun) ||
                option.BulletPrefab == Entity.Null ||
                !entityManager.Exists(option.BulletPrefab))
            {
                continue;
            }

            // 快照数值覆盖基础值，升级后的射程和弹速与本地实弹一致。
            if (entityManager.HasBuffer<NetworkRoomWeapon>(networkEntity))
            {
                var runtimes = entityManager.GetBuffer<NetworkRoomWeapon>(networkEntity);
                for (var r = 0; r < runtimes.Length; r++)
                {
                    var runtime = runtimes[r];
                    if (runtime.RoomPlayerId != fire.RoomPlayerId || runtime.WeaponId != fire.WeaponId) continue;
                    option.MoveSpeed = runtime.BulletMoveSpeed;
                    option.DetectionSize = new float3(runtime.DetectionSize);
                    break;
                }
            }
            var count = option.Type == PlayerWeaponOptionType.Shotgun ? ShotgunPattern.PelletCount : 1;
            var forward = math.normalizesafe(new float3(fire.Direction.x, 0f, fire.Direction.y), math.forward());
            for (var pellet = 0; pellet < count; pellet++)
            {
                var pelletFire = fire;
                var direction = count == 1 ? forward : ShotgunPattern.Direction(forward, pellet);
                pelletFire.Direction = new float2(direction.x, direction.z);
                var bullet = entityManager.Instantiate(option.BulletPrefab);
                ConfigureBullet(entityManager, bullet, pelletFire, option);
            }
        }

        // 结构变化完成后重新取得 Buffer，再写回暂时无法解析的事件。
        if (pending.Length > 0 && entityManager.Exists(networkEntity))
        {
            var remaining = entityManager.GetBuffer<NetworkRemoteWeaponFire>(networkEntity);
            for (var index = 0; index < pending.Length; index++)
            {
                remaining.Add(pending[index]);
            }
        }
    }

    private static void ConfigureBullet(
        EntityManager entityManager,
        Entity bullet,
        NetworkRemoteWeaponFire fire,
        PlayerWeaponOption option)
    {
        RemoveBulletComponents(entityManager, bullet);

        var direction = math.normalizesafe(
            new float3(fire.Direction.x, 0f, fire.Direction.y),
            new float3(1f, 0f, 0f));
        if (entityManager.HasComponent<LocalTransform>(bullet))
        {
            var transform = entityManager.GetComponentData<LocalTransform>(bullet);
            transform.Position = fire.Position + new float3(
                0f,
                NetworkPlayerPresentationConstants.PlayerCenterHeightAboveGround,
                0f);
            transform.Rotation = quaternion.LookRotationSafe(direction, math.up());
            entityManager.SetComponentData(bullet, transform);
        }

        var data = new StraightBulletData
        {
            WeaponId = fire.WeaponId,
            MoveSpeed = option.MoveSpeed,
            AttackDamage = 0,
            Owner = Entity.Null,
        };
        if (entityManager.HasComponent<StraightBulletData>(bullet))
        {
            entityManager.SetComponentData(bullet, data);
        }
        else
        {
            entityManager.AddComponentData(bullet, data);
        }

        entityManager.AddComponentData(bullet, new NetworkRemoteStraightBullet
        {
            RemainingSeconds = option.Type == PlayerWeaponOptionType.Shotgun
                ? option.DetectionSize.x / math.max(0.01f, option.MoveSpeed) : 5f,
        });
        entityManager.SetName(bullet, "Weapon_Remote_Straight_Bullet");
    }

    private static void RemoveBulletComponents(EntityManager entityManager, Entity bullet)
    {
        NetworkWeaponEcsUtility.Remove<PhysicsCollider>(entityManager, bullet);
        NetworkWeaponEcsUtility.Remove<PhysicsMass>(entityManager, bullet);
        NetworkWeaponEcsUtility.Remove<PhysicsVelocity>(entityManager, bullet);
        NetworkWeaponEcsUtility.Remove<AreaBulletData>(entityManager, bullet);
        NetworkWeaponEcsUtility.Remove<CircleBulletData>(entityManager, bullet);
        NetworkWeaponEcsUtility.Remove<CircleBulletOrbit>(entityManager, bullet);
        NetworkWeaponEcsUtility.Remove<NetworkRemoteStraightBullet>(entityManager, bullet);
        NetworkWeaponEcsUtility.Remove<Parent>(entityManager, bullet);
    }

    private static bool TryFindWeapon(
        NativeList<PlayerWeaponOption> options,
        FixedString64Bytes weaponId,
        out PlayerWeaponOption option)
    {
        for (var index = 0; index < options.Length; index++)
        {
            if (options[index].WeaponId == weaponId)
            {
                option = options[index];
                return true;
            }
        }

        option = default;
        return false;
    }

}

/// <summary>
/// 检测远端视觉子弹是否已经进入敌人的碰撞范围。
///
/// 远端子弹故意没有 PhysicsCollider，避免本地重复触发伤害；因此这里用
/// PhysicsWorldSingleton 查询敌人的碰撞体，只把命中结果用于销毁视觉实体。
/// </summary>
[UpdateInGroup(typeof(SimulationSystemGroup), OrderLast = true)]
[UpdateAfter(typeof(MoveBulletSystem))]
[UpdateBefore(typeof(NetworkRemoteStraightBulletLifetimeSystem))]
public partial struct NetworkRemoteStraightBulletHitSystem : ISystem
{
    private const float HitProbeRadius = 0.2f;

    public void OnUpdate(ref SystemState state)
    {
        if (!SystemAPI.HasSingleton<PhysicsWorldSingleton>())
        {
            return;
        }

        var physicsWorld = SystemAPI.GetSingleton<PhysicsWorldSingleton>();
        var ecb = new EntityCommandBuffer(state.WorldUpdateAllocator);
        var hits = new NativeList<DistanceHit>(state.WorldUpdateAllocator);

        foreach (var (transform, _, bulletEntity) in
                 SystemAPI.Query<RefRO<LocalTransform>, RefRO<NetworkRemoteStraightBullet>>()
                     .WithEntityAccess())
        {
            hits.Clear();
            if (!physicsWorld.OverlapSphere(
                    transform.ValueRO.Position,
                    HitProbeRadius,
                    ref hits,
                    CollisionFilter.Default))
            {
                continue;
            }

            for (var index = 0; index < hits.Length; index++)
            {
                var hitEntity = hits[index].Entity;
                if (hitEntity == Entity.Null ||
                    (!state.EntityManager.HasComponent<EnemyTag>(hitEntity) &&
                     !state.EntityManager.HasComponent<NetworkEnemyTag>(hitEntity)))
                {
                    continue;
                }

                // 这里只销毁远端表现，不写 DamageThisFrame，也不发送命中意图。
                ecb.DestroyEntity(bulletEntity);
                break;
            }
        }

        ecb.Playback(state.EntityManager);
    }
}

/// <summary>按生命周期清理已经飞出屏幕的远端视觉子弹。</summary>
[UpdateInGroup(typeof(SimulationSystemGroup), OrderLast = true)]
[UpdateAfter(typeof(MoveBulletSystem))]
public partial struct NetworkRemoteStraightBulletLifetimeSystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        var ecb = new EntityCommandBuffer(state.WorldUpdateAllocator);
        foreach (var (lifetime, entity) in
                 SystemAPI.Query<RefRW<NetworkRemoteStraightBullet>>().WithEntityAccess())
        {
            lifetime.ValueRW.RemainingSeconds -= SystemAPI.Time.DeltaTime;
            if (lifetime.ValueRO.RemainingSeconds <= 0f)
            {
                ecb.DestroyEntity(entity);
            }
        }

        ecb.Playback(state.EntityManager);
    }
}
#endif
