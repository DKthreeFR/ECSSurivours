#if FANTASY_UNITY
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Scenes;
using Unity.Transforms;
using UnityEngine;

/// <summary>标记一枚由服务端投射物快照创建的纯显示子弹。</summary>
public struct NetworkEnemyProjectileTag : IComponentData
{
}

/// <summary>
/// 远程敌人子弹的客户端显示状态。
/// 它只保存两份服务端位置之间的插值数据，不参与本地伤害。
/// </summary>
public struct NetworkEnemyProjectileDisplay : IComponentData
{
    public long ProjectileId;
    public long SourceEnemyId;
    public float3 FromPosition;
    public float3 TargetPosition;
    public float3 Velocity;
    public float ElapsedSeconds;
    public float DurationSeconds;
    public long TargetServerTick;
    public bool IsInitialized;
}

/// <summary>
/// 根据服务端的 EnemyProjectileState 创建、更新和清理远程敌人子弹。
/// 该系统放在 Enemy 模块中，与本地 YuanChengEnemyBullet 系统完全分离。
/// </summary>
[UpdateInGroup(typeof(SceneSystemGroup), OrderLast = true)]
[UpdateAfter(typeof(NetworkEnemySpawnSystem))]
public partial struct NetworkEnemyProjectileDisplaySystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<NetworkEnemySnapshotState>();
    }

    /// <summary>
    /// 应用当前房间的完整投射物快照；快照中消失的 ID 会销毁本地显示实体。
    /// </summary>
    public void OnUpdate(ref SystemState state)
    {
        var entityManager = state.EntityManager;
        if (!SystemAPI.TryGetSingletonEntity<NetworkEnemySnapshotState>(out var snapshotEntity) ||
            !entityManager.HasBuffer<NetworkEnemyProjectileState>(snapshotEntity))
        {
            return;
        }

        var snapshotState = entityManager.GetComponentData<NetworkEnemySnapshotState>(snapshotEntity);
        var snapshots = entityManager.GetBuffer<NetworkEnemyProjectileState>(snapshotEntity);
        using var snapshotIds = new NativeHashSet<long>(math.max(1, snapshots.Length), Allocator.Temp);
        foreach (var snapshot in snapshots)
        {
            if (snapshot.ProjectileId != 0)
            {
                snapshotIds.Add(snapshot.ProjectileId);
            }
        }

        var ecb = new EntityCommandBuffer(state.WorldUpdateAllocator);
        using var existing = new NativeHashMap<long, Entity>(math.max(1, snapshots.Length), Allocator.Temp);
        foreach (var (display, entity) in
                 SystemAPI.Query<RefRO<NetworkEnemyProjectileDisplay>>().WithAll<NetworkEnemyProjectileTag>()
                     .WithEntityAccess())
        {
            existing.TryAdd(display.ValueRO.ProjectileId, entity);
            if (!snapshotState.IsValid || !snapshotIds.Contains(display.ValueRO.ProjectileId))
            {
                ecb.DestroyEntity(entity);
            }
        }

        using var pending = new NativeList<PendingProjectile>(Allocator.Temp);
        foreach (var snapshot in snapshots)
        {
            if (snapshot.ProjectileId == 0)
            {
                continue;
            }

            var position = NetworkEnemyPresentationConstants.ToPresentationPosition(snapshot.Position);
            if (existing.TryGetValue(snapshot.ProjectileId, out var entity) && entityManager.Exists(entity))
            {
                UpdateExisting(entityManager, entity, snapshot, position, snapshotState.ServerTick);
                continue;
            }

            if (TryFindBulletPrefab(entityManager, snapshot.SourceEnemyId, out var prefab))
            {
                pending.Add(new PendingProjectile
                {
                    Snapshot = snapshot,
                    Prefab = prefab,
                    ServerTick = snapshotState.ServerTick
                });
            }
        }

        // 查询结束后才实例化，避免在 SystemAPI.Query 遍历期间发生结构变化。
        for (var index = 0; index < pending.Length; index++)
        {
            CreateDisplay(entityManager, ecb, pending[index]);
        }

        ecb.Playback(entityManager);
    }

    private struct PendingProjectile
    {
        public NetworkEnemyProjectileState Snapshot;
        public Entity Prefab;
        public long ServerTick;
    }

    /// <summary>把一份新快照写入已存在的显示实体，供下一帧插值。</summary>
    private static void UpdateExisting(EntityManager entityManager, Entity entity,
        NetworkEnemyProjectileState snapshot, float3 targetPosition, long serverTick)
    {
        var display = entityManager.GetComponentData<NetworkEnemyProjectileDisplay>(entity);
        // ECS Buffer 会在两次网络快照之间被多个渲染帧重复读取。
        // 同一个 ServerTick 不能重复重置插值，否则 ElapsedSeconds 永远到不了目标值。
        if (display.TargetServerTick >= serverTick)
        {
            return;
        }

        var currentPosition = entityManager.HasComponent<LocalTransform>(entity)
            ? entityManager.GetComponentData<LocalTransform>(entity).Position
            : targetPosition;
        if (!display.IsInitialized)
        {
            display.FromPosition = currentPosition;
            display.TargetPosition = targetPosition;
            display.IsInitialized = true;
        }
        else
        {
            // 从当前画面位置开始，而不是从上一份目标位置开始，避免快照到达时产生回跳。
            display.FromPosition = currentPosition;
            display.TargetPosition = targetPosition;
        }

        display.ProjectileId = snapshot.ProjectileId;
        display.SourceEnemyId = snapshot.SourceEnemyId;
        display.Velocity = snapshot.Velocity;
        display.ElapsedSeconds = 0f;
        display.DurationSeconds = NetworkEnemyInterpolationConstants.ServerTickIntervalSeconds;
        display.TargetServerTick = serverTick;
        entityManager.SetComponentData(entity, display);
    }

    /// <summary>从对应敌人预制体的 RangedEnemyData/BossOneData 找到子弹预制体。</summary>
    private static bool TryFindBulletPrefab(EntityManager entityManager, long sourceEnemyId,
        out Entity prefab)
    {
        prefab = Entity.Null;
        using var enemies = entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<NetworkEnemyIdentity>())
            .ToEntityArray(Allocator.Temp);
        Entity enemyEntity = Entity.Null;
        foreach (var candidate in enemies)
        {
            var identity = entityManager.GetComponentData<NetworkEnemyIdentity>(candidate);
            if (identity.EnemyId == sourceEnemyId)
            {
                enemyEntity = candidate;
                break;
            }
        }

        if (enemyEntity == Entity.Null ||
            !entityManager.HasComponent<NetworkEnemyIdentity>(enemyEntity))
        {
            return false;
        }

        var type = entityManager.GetComponentData<NetworkEnemyIdentity>(enemyEntity).EnemyType;
        using var registryQuery = entityManager.CreateEntityQuery(
            ComponentType.ReadOnly<EnemyWaveData>(),
            ComponentType.ReadOnly<NetworkEnemyPrefabReference>());
        if (registryQuery.IsEmpty)
        {
            return false;
        }

        var registryEntity = registryQuery.GetSingletonEntity();
        var registry = entityManager.GetBuffer<NetworkEnemyPrefabReference>(registryEntity);
        foreach (var entry in registry)
        {
            if (entry.EnemyType != type || entry.Prefab == Entity.Null ||
                !entityManager.Exists(entry.Prefab))
            {
                continue;
            }

            var enemyPrefab = entry.Prefab;
            if (entityManager.HasComponent<RangedEnemyData>(enemyPrefab))
            {
                prefab = entityManager.GetComponentData<RangedEnemyData>(enemyPrefab).BulletPrefab;
            }
            else if (entityManager.HasComponent<BossOneData>(enemyPrefab))
            {
                prefab = entityManager.GetComponentData<BossOneData>(enemyPrefab).BulletPrefab;
            }

            return prefab != Entity.Null && entityManager.Exists(prefab);
        }

        return false;
    }

    /// <summary>实例化纯显示子弹，移除本地伤害、碰撞和单机生命周期组件。</summary>
    private static void CreateDisplay(EntityManager entityManager, EntityCommandBuffer ecb,
        PendingProjectile pending)
    {
        var snapshot = pending.Snapshot;
        var bullet = ecb.Instantiate(pending.Prefab);
        var position = NetworkEnemyPresentationConstants.ToPresentationPosition(snapshot.Position);
        var direction = math.normalizesafe(snapshot.Velocity, new float3(1f, 0f, 0f));
        var transform = entityManager.GetComponentData<LocalTransform>(pending.Prefab);
        transform.Position = position;
        transform.Rotation = quaternion.LookRotationSafe(direction, math.up());
        ecb.SetComponent(bullet, transform);

        RemoveIfPresent<RangedEnemyData>(entityManager, ecb, bullet, pending.Prefab);
        RemoveIfPresent<YuanChengEnemyBulletData>(entityManager, ecb, bullet, pending.Prefab);
        RemoveIfPresent<YuanChengEnemyBulletLifetime>(entityManager, ecb, bullet, pending.Prefab);
        RemoveIfPresent<DestroyEntityFlag>(entityManager, ecb, bullet, pending.Prefab);
        RemoveIfPresent<PhysicsCollider>(entityManager, ecb, bullet, pending.Prefab);
        RemoveIfPresent<PhysicsMass>(entityManager, ecb, bullet, pending.Prefab);
        RemoveIfPresent<PhysicsVelocity>(entityManager, ecb, bullet, pending.Prefab);
        ecb.AddComponent(bullet, new NetworkEnemyProjectileTag());
        ecb.AddComponent(bullet, new NetworkEnemyProjectileDisplay
        {
            ProjectileId = snapshot.ProjectileId,
            SourceEnemyId = snapshot.SourceEnemyId,
            FromPosition = position,
            TargetPosition = position,
            Velocity = snapshot.Velocity,
            DurationSeconds = NetworkEnemyInterpolationConstants.ServerTickIntervalSeconds,
            TargetServerTick = pending.ServerTick,
            IsInitialized = true
        });
        ecb.SetName(bullet, $"EnemyProjectile_Remote_{snapshot.ProjectileId}");
    }

    private static void RemoveIfPresent<T>(EntityManager entityManager, EntityCommandBuffer ecb,
        Entity entity, Entity prefab) where T : unmanaged, IComponentData
    {
        if (entityManager.HasComponent<T>(prefab))
        {
            ecb.RemoveComponent<T>(entity);
        }
    }
}

/// <summary>在两份服务端投射物快照之间平滑移动远端子弹。</summary>
[UpdateInGroup(typeof(SimulationSystemGroup), OrderLast = true)]
[UpdateAfter(typeof(NetworkEnemyPositionSyncSystem))]
public partial struct NetworkEnemyProjectileInterpolationSystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        var deltaTime = SystemAPI.Time.DeltaTime;
        foreach (var (transform, display) in
                 SystemAPI.Query<RefRW<LocalTransform>, RefRW<NetworkEnemyProjectileDisplay>>()
                     .WithAll<NetworkEnemyProjectileTag>())
        {
            ref var value = ref display.ValueRW;
            value.ElapsedSeconds += deltaTime;
            var factor = value.DurationSeconds <= 0f
                ? 1f
                : math.saturate(value.ElapsedSeconds / value.DurationSeconds);
            transform.ValueRW.Position = math.lerp(value.FromPosition, value.TargetPosition, factor);

            var direction = math.normalizesafe(value.Velocity, new float3(1f, 0f, 0f));
            transform.ValueRW.Rotation = quaternion.LookRotationSafe(direction, math.up());
        }
    }
}
#endif
