#if FANTASY_UNITY
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Entities.Serialization;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Scenes;
using Unity.Transforms;
using UnityEngine;

/// <summary>
/// 根据服务端敌人快照创建、更新和清理客户端 ECS 敌人。
/// EnemyWaveConfigSO 在这里仅作为预制体注册表，不再负责决定敌人何时生成。
/// </summary>
[UpdateInGroup(typeof(SceneSystemGroup), OrderLast = true)]
[UpdateAfter(typeof(NetworkRemotePlayerSpawnSystem))]
public partial struct NetworkEnemySpawnSystem : ISystem
{
    /// <summary>
    /// ECS 创建系统时执行一次。
    /// NetworkEnemySnapshotState 是 FantasyNetworkEcsBridge 创建的网络数据容器；
    /// 没有这个容器，就说明网络桥接还没有准备好，系统不会进入 OnUpdate。
    /// </summary>
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<NetworkEnemySnapshotState>();
    }

    public void OnUpdate(ref SystemState state)
    {
        // 这个系统运行在 Unity ECS 主线程，负责把网络层的“纯数据”变成 ECS 实体。
        // Fantasy 的 Session 和对象池消息不会进入这里，避免网络对象生命周期影响 ECS。
        var entityManager = state.EntityManager;
        if (!SystemAPI.TryGetSingletonEntity<NetworkEnemySnapshotState>(out var snapshotEntity))
        {
            // 没有网络状态实体时，当前场景还没有可读取的敌人快照。
            return;
        }

        // 读取本帧网络桥接发布的房间、服务端 Tick 和有效标记。
        var snapshotState = entityManager.GetComponentData<NetworkEnemySnapshotState>(snapshotEntity);

        // 身份校验保证“旧房间的敌人快照”不会污染新房间。
        // RoomId 必须同时匹配当前客户端身份和快照所属房间。
        var identityValid = SystemAPI.TryGetSingleton<NetworkPlayerIdentity>(out var identity) &&
                            identity.IsValid && identity.RoomId == snapshotState.RoomId;
        var canApplySnapshot = snapshotState.IsValid && identityValid &&
                               entityManager.HasBuffer<NetworkEnemyState>(snapshotEntity);

        // 先把本次快照中的 EnemyId 放入集合。
        // 后面清理旧实体时只需要 Contains 查询，不必反复遍历整个快照。
        using var snapshotIds = BuildSnapshotIds(entityManager, snapshotEntity, canApplySnapshot);
        using var killedIds = BuildKilledIds(entityManager, snapshotEntity, canApplySnapshot);

        // EntityCommandBuffer 先记录创建、删除和组件修改，最后统一 Playback。
        // 这样不会在遍历 ECS 查询的过程中直接改变实体结构。
        var ecb = new EntityCommandBuffer(state.WorldUpdateAllocator);
        // 第一步：清理服务端已经不存在的敌人。
        // 第二步：更新仍存在的实体，或实例化快照中的新实体。
        var removedCount = CleanupObsoleteEnemies(entityManager, ecb, snapshotState,
            canApplySnapshot, snapshotIds, killedIds);
        var spawnedCount = ApplySnapshot(entityManager, ecb, snapshotEntity, snapshotState,
            canApplySnapshot);

        // 执行前面记录的实体创建、组件修改和销毁命令。
        ecb.Playback(entityManager);

        if (removedCount > 0)
        {
            Debug.Log($"[FantasyNetEnemy] 远端敌人实体已清理: Count={removedCount}");
        }

        if (spawnedCount > 0)
        {
            Debug.Log($"[FantasyNetEnemy] 远端敌人实体已生成: Count={spawnedCount}, " +
                      $"RoomId={snapshotState.RoomId}");
        }
    }

    /// <summary>把快照中的有效 EnemyId 建成集合，供清理阶段快速判断。</summary>
    private static NativeHashSet<long> BuildSnapshotIds(EntityManager entityManager,
        Entity snapshotEntity, bool canApplySnapshot)
    {
        var count = canApplySnapshot
            ? math.max(1, entityManager.GetBuffer<NetworkEnemyState>(snapshotEntity).Length)
            : 1;
        var ids = new NativeHashSet<long>(count, Allocator.Temp);
        if (!canApplySnapshot)
        {
            return ids;
        }

        foreach (var snapshot in entityManager.GetBuffer<NetworkEnemyState>(snapshotEntity))
        {
            if (snapshot.EnemyId != 0)
            {
                ids.Add(snapshot.EnemyId);
            }
        }

        return ids;
    }

    /// <summary>本次快照携带的服务端击杀 ID，只有它们才播放死亡表现。</summary>
    private static NativeHashSet<long> BuildKilledIds(EntityManager entityManager,
        Entity snapshotEntity, bool canApplySnapshot)
    {
        var hasBuffer = canApplySnapshot &&
                        entityManager.HasBuffer<NetworkEnemyKilledState>(snapshotEntity);
        var count = hasBuffer
            ? math.max(1, entityManager.GetBuffer<NetworkEnemyKilledState>(snapshotEntity).Length)
            : 1;
        var ids = new NativeHashSet<long>(count, Allocator.Temp);
        if (hasBuffer)
        {
            foreach (var killed in entityManager.GetBuffer<NetworkEnemyKilledState>(snapshotEntity))
            {
                if (killed.EnemyId != 0)
                {
                    ids.Add(killed.EnemyId);
                }
            }
        }

        return ids;
    }

    /// <summary>删除旧房间、过期快照或服务端已销毁的远端敌人。</summary>
    private static int CleanupObsoleteEnemies(EntityManager entityManager,
        EntityCommandBuffer ecb,
        NetworkEnemySnapshotState snapshotState, bool canApplySnapshot,
        NativeHashSet<long> snapshotIds, NativeHashSet<long> killedIds)
    {
        var removedCount = 0;
        // 用普通 EntityQuery 读取实体快照，避免静态辅助方法触发 SystemAPI 代码生成限制。
        using var query = entityManager.CreateEntityQuery(
            ComponentType.ReadOnly<NetworkEnemyTag>(),
            ComponentType.ReadOnly<NetworkEnemyIdentity>());
        using var enemies = query.ToEntityArray(Allocator.Temp);
        foreach (var enemyEntity in enemies)
        {
            var identity = entityManager.GetComponentData<NetworkEnemyIdentity>(enemyEntity);
            var keep = canApplySnapshot && identity.RoomId == snapshotState.RoomId &&
                       snapshotIds.Contains(identity.EnemyId);
            if (keep)
            {
                continue;
            }

            var sameRoom = canApplySnapshot && identity.RoomId == snapshotState.RoomId;
            // 死亡中的显示实体已不在服务端存活列表里，等待本地消融完成后销毁。
            if (sameRoom && entityManager.HasComponent<CharacterDead>(enemyEntity) &&
                entityManager.IsComponentEnabled<CharacterDead>(enemyEntity))
            {
                continue;
            }

            if (sameRoom && killedIds.Contains(identity.EnemyId) &&
                StartDeathPresentation(entityManager, ecb, enemyEntity))
            {
                continue;
            }

            DestroyLinkedEntityGroup(entityManager, ecb, enemyEntity);
            removedCount++;
        }

        return removedCount;
    }

    /// <summary>权威击杀后保留显示实体，先闪红，再交给现有死亡消融系统。</summary>
    private static bool StartDeathPresentation(EntityManager entityManager,
        EntityCommandBuffer ecb, Entity enemy)
    {
        if (!entityManager.HasComponent<CharacterDead>(enemy) ||
            !entityManager.HasComponent<CharacterHitFlashState>(enemy) ||
            !entityManager.HasComponent<CharacterHitFlashAmount>(enemy) ||
            !entityManager.HasComponent<CharacterDissolveState>(enemy) ||
            !entityManager.HasComponent<CharacterDissolveAmount>(enemy))
        {
            return false;
        }

        ecb.SetComponentEnabled<CharacterDead>(enemy, true);
        ecb.SetComponent(enemy, new CharacterHitFlashState
        {
            RemainingTime = CharacterHitFlashSettings.DurationSeconds
        });
        ecb.SetComponent(enemy, new CharacterHitFlashAmount
        {
            Value = CharacterHitFlashSettings.MaximumAmount
        });
        if (entityManager.HasComponent<NetworkEnemyHealth>(enemy))
        {
            var health = entityManager.GetComponentData<NetworkEnemyHealth>(enemy);
            health.CurrentHp = 0;
            ecb.SetComponent(enemy, health);
        }

        return true;
    }

    /// <summary>按照服务端完整快照更新已有实体并创建缺失实体。</summary>
    private static int ApplySnapshot(EntityManager entityManager, EntityCommandBuffer ecb,
        Entity snapshotEntity, NetworkEnemySnapshotState snapshotState, bool canApplySnapshot)
    {
        if (!canApplySnapshot || !TryGetPrefabRegistry(entityManager, out var registryEntity))
        {
            return 0;
        }

        var registry = entityManager.GetBuffer<NetworkEnemyPrefabReference>(registryEntity);
        var snapshots = entityManager.GetBuffer<NetworkEnemyState>(snapshotEntity);
        using var pathIndex = new EnemyPathIndex(
            entityManager.GetBuffer<NetworkEnemyPathNodeState>(snapshotEntity));
        // 一次建立当前远端实体索引，避免每个快照敌人都创建/遍历一次 ECS Query。
        var existingEnemies = BuildExistingEnemyIndex(entityManager);
        var spawnedCount = 0;
        foreach (var snapshot in snapshots)
        {
            if (snapshot.EnemyId == 0 || !TryFindPrefab(registry, snapshot.EnemyType, out var prefab) ||
                prefab == Entity.Null || !entityManager.Exists(prefab))
            {
                continue;
            }

            if (existingEnemies.TryGetValue((snapshotState.RoomId, snapshot.EnemyId), out var existingEnemy))
            {
                UpdateExistingEnemy(entityManager, ecb, existingEnemy, snapshot, snapshotState.ServerTick, pathIndex);
                continue;
            }

            CreateRemoteEnemy(entityManager, ecb, prefab, snapshotState, snapshot, pathIndex);
            spawnedCount++;
        }

        return spawnedCount;
    }

    /// <summary>更新一个已经存在的远端敌人的血量和插值目标。</summary>
    private static void UpdateExistingEnemy(EntityManager entityManager, EntityCommandBuffer ecb,
        Entity enemy, NetworkEnemyState snapshot, long serverTick,
        EnemyPathIndex pathIndex)
    {
        SetHealth(entityManager, ecb, enemy, snapshot.MaxHp, snapshot.CurrentHp);
        var hasPath = entityManager.HasBuffer<NetworkEnemyPathNode>(enemy);
        var hasInterpolation = entityManager.HasComponent<NetworkEnemyInterpolationState>(enemy);
        var previous = hasInterpolation
            ? entityManager.GetComponentData<NetworkEnemyInterpolationState>(enemy) : default;
        if (!hasPath) ecb.AddBuffer<NetworkEnemyPathNode>(enemy);
        if (!hasPath || !previous.IsInitialized || serverTick > previous.TargetServerTick)
            pathIndex.CopyTo(snapshot.EnemyId, ecb.SetBuffer<NetworkEnemyPathNode>(enemy));
        var position = NetworkEnemyPresentationConstants.ToPresentationPosition(snapshot.Position);
        var rotation = quaternion.RotateY(snapshot.RotationY);

        if (!entityManager.HasComponent<NetworkEnemyInterpolationState>(enemy))
        {
            ecb.AddComponent(enemy, CreateInterpolation(position, rotation, serverTick));
            if (entityManager.HasComponent<LocalTransform>(enemy))
            {
                var transform = entityManager.GetComponentData<LocalTransform>(enemy);
                transform.Position = position;
                transform.Rotation = rotation;
                ecb.SetComponent(enemy, transform);
            }
            return;
        }

        var interpolation = entityManager.GetComponentData<NetworkEnemyInterpolationState>(enemy);
        if (!interpolation.IsInitialized)
        {
            ecb.SetComponent(enemy, CreateInterpolation(position, rotation, serverTick));
            return;
        }

        if (serverTick <= interpolation.TargetServerTick)
        {
            return;
        }

        var tickGap = serverTick - interpolation.TargetServerTick;
        if (tickGap < 1)
        {
            tickGap = 1;
        }
        interpolation.FromPosition = interpolation.TargetPosition;
        interpolation.TargetPosition = position;
        interpolation.FromRotation = interpolation.TargetRotation;
        interpolation.TargetRotation = rotation;
        interpolation.TargetServerTick = serverTick;
        interpolation.ElapsedSeconds = 0f;
        interpolation.DurationSeconds = math.min(
            tickGap * NetworkEnemyInterpolationConstants.ServerTickIntervalSeconds,
            NetworkEnemyInterpolationConstants.MaximumInterpolationDurationSeconds);
        ecb.SetComponent(enemy, interpolation);
    }

    /// <summary>统一设置网络敌人的权威血量组件，兼容缺少组件的旧预制体。</summary>
    private static void SetHealth(EntityManager entityManager, EntityCommandBuffer ecb,
        Entity enemy, int maxHp, int currentHp)
    {
        var health = new NetworkEnemyHealth { MaxHp = maxHp, CurrentHp = currentHp };
        if (entityManager.HasComponent<NetworkEnemyHealth>(enemy))
        {
            var previousHp = entityManager.GetComponentData<NetworkEnemyHealth>(enemy).CurrentHp;
            if (previousHp > currentHp && currentHp > 0 &&
                entityManager.HasComponent<CharacterHitFlashState>(enemy))
            {
                ecb.SetComponent(enemy, new CharacterHitFlashState
                {
                    RemainingTime = CharacterHitFlashSettings.DurationSeconds
                });
            }
            ecb.SetComponent(enemy, health);
        }
        else
        {
            ecb.AddComponent(enemy, health);
        }
    }

    /// <summary>创建一份从权威位置开始的插值状态。</summary>
    private static NetworkEnemyInterpolationState CreateInterpolation(float3 position,
        quaternion rotation, long serverTick)
    {
        return new NetworkEnemyInterpolationState
        {
            FromPosition = position,
            TargetPosition = position,
            FromRotation = rotation,
            TargetRotation = rotation,
            TargetServerTick = serverTick,
            DurationSeconds = NetworkEnemyInterpolationConstants.ServerTickIntervalSeconds,
            IsInitialized = true
        };
    }

    /// <summary>实例化并配置一名只由服务端快照驱动的远端敌人。</summary>
    private static void CreateRemoteEnemy(EntityManager entityManager, EntityCommandBuffer ecb,
        Entity prefab, NetworkEnemySnapshotState snapshotState, NetworkEnemyState snapshot,
        EnemyPathIndex pathIndex)
    {
        var enemy = ecb.Instantiate(prefab);
        ecb.RemoveComponent<EnemyTag>(enemy);
        ecb.RemoveComponent<EnemyAttackData>(enemy);
        ecb.RemoveComponent<EnemyCooldownExpirationTimestamp>(enemy);

        // 远端敌人保留运动学 Physics 组件，才能被本地武器的 TriggerEvent 检测到；
        // 运动学质量又能避免本地物理把服务端权威实体推走。
        ConfigureKinematicPhysics(entityManager, ecb, prefab, enemy);
        ecb.AddComponent<NetworkEnemyTag>(enemy);
        ecb.AddComponent(enemy, new NetworkEnemyIdentity
        {
            RoomId = snapshotState.RoomId,
            EnemyId = snapshot.EnemyId,
            EnemyType = snapshot.EnemyType
        });
        ecb.AddComponent(enemy, new NetworkEnemyHealth
        {
            MaxHp = snapshot.MaxHp,
            CurrentHp = snapshot.CurrentHp
        });
        pathIndex.CopyTo(snapshot.EnemyId, ecb.AddBuffer<NetworkEnemyPathNode>(enemy));

        var position = NetworkEnemyPresentationConstants.ToPresentationPosition(snapshot.Position);
        var rotation = quaternion.RotateY(snapshot.RotationY);
        ecb.AddComponent(enemy, CreateInterpolation(position, rotation, snapshotState.ServerTick));
        ecb.SetName(enemy, $"Enemy_Remote_{snapshot.EnemyId}");

        if (entityManager.HasComponent<LocalTransform>(prefab))
        {
            var transform = entityManager.GetComponentData<LocalTransform>(prefab);
            transform.Position = position;
            transform.Rotation = rotation;
            ecb.SetComponent(enemy, transform);
        }
    }

    /// <summary>替换远端敌人当前的服务端剩余路径。</summary>
    // 以索引链保存每只敌人的节点顺序，非连续的同 ID 节点也保持原始次序。
    private struct EnemyPathIndex : System.IDisposable
    {
        private DynamicBuffer<NetworkEnemyPathNodeState> source;
        private NativeHashMap<long, int2> ranges;
        private NativeArray<int> next;

        public EnemyPathIndex(DynamicBuffer<NetworkEnemyPathNodeState> nodes)
        {
            source = nodes;
            ranges = new NativeHashMap<long, int2>(math.max(1, nodes.Length), Allocator.Temp);
            next = new NativeArray<int>(nodes.Length, Allocator.Temp);
            for (var index = 0; index < nodes.Length; index++)
            {
                next[index] = -1;
                var id = nodes[index].EnemyId;
                if (ranges.TryGetValue(id, out var range))
                {
                    next[range.y] = index;
                    ranges[id] = new int2(range.x, index);
                }
                else ranges.Add(id, new int2(index, index));
            }
        }

        public void CopyTo(long enemyId, DynamicBuffer<NetworkEnemyPathNode> target)
        {
            if (!ranges.TryGetValue(enemyId, out var range)) return;
            for (var index = range.x; index >= 0; index = next[index])
                target.Add(new NetworkEnemyPathNode { Position = source[index].Position });
        }

        public void Dispose()
        {
            ranges.Dispose();
            next.Dispose();
        }
    }

    /// <summary>把远端敌人配置为不会被本地物理推动、但可参与触发检测的运动学实体。</summary>
    private static void ConfigureKinematicPhysics(EntityManager entityManager, EntityCommandBuffer ecb,
        Entity prefab, Entity enemy)
    {
        var collider = entityManager.GetComponentData<PhysicsCollider>(prefab);
        var mass = PhysicsMass.CreateKinematic(collider.MassProperties);
        if (entityManager.HasComponent<PhysicsMass>(prefab))
        {
            ecb.SetComponent(enemy, mass);
        }
        else
        {
            ecb.AddComponent(enemy, mass);
        }

        if (entityManager.HasComponent<PhysicsVelocity>(prefab))
        {
            ecb.SetComponent(enemy, new PhysicsVelocity());
        }
        else
        {
            ecb.AddComponent(enemy, new PhysicsVelocity());
        }
    }

    private static bool TryGetPrefabRegistry(
        EntityManager entityManager,
        out Entity registryEntity)
    {
        // EnemyWaveAuthoring 会在同一个配置实体上添加 EnemyWaveData 和注册表 Buffer。
        // 通过这两个组件找到它，不依赖场景 GameObject 名称或层级路径。
        using var query = entityManager.CreateEntityQuery(
            ComponentType.ReadOnly<EnemyWaveData>(),
            ComponentType.ReadOnly<NetworkEnemyPrefabReference>());
        if (query.IsEmpty)
        {
            // 可能还没有完成 SubScene 烘焙/加载，稍后再尝试。
            registryEntity = Entity.Null;
            return false;
        }

        registryEntity = query.GetSingletonEntity();
        return true;
    }

    private static bool TryFindPrefab(
        DynamicBuffer<NetworkEnemyPrefabReference> registry,
        int enemyType,
        out Entity prefab)
    {
        // 当前注册表规模很小，线性查找足够直观；以后敌人类型很多时再换 NativeHashMap。
        foreach (var entry in registry)
        {
            if (entry.EnemyType == enemyType)
            {
                prefab = entry.Prefab;
                return true;
            }
        }

        prefab = Entity.Null;
        return false;
    }

    private static Dictionary<(long RoomId, long EnemyId), Entity> BuildExistingEnemyIndex(
        EntityManager entityManager)
    {
        // EnemyId 比客户端临时 Entity 索引稳定，场景重载或实体顺序变化不会导致错配。
        var index = new Dictionary<(long RoomId, long EnemyId), Entity>();
        using var query = entityManager.CreateEntityQuery(
            ComponentType.ReadOnly<NetworkEnemyTag>(),
            ComponentType.ReadOnly<NetworkEnemyIdentity>());
        using var entities = query.ToEntityArray(Allocator.Temp);
        foreach (var candidate in entities)
        {
            var identity = entityManager.GetComponentData<NetworkEnemyIdentity>(candidate);
            index[(identity.RoomId, identity.EnemyId)] = candidate;
        }

        return index;
    }

    private static void DestroyLinkedEntityGroup(
        EntityManager entityManager,
        EntityCommandBuffer ecb,
        Entity rootEntity)
    {
        // 一个 ECS 敌人预制体可能包含根实体和多个渲染/特效子实体。
        // 只销毁根实体可能留下子实体，因此优先销毁整个 LinkedEntityGroup。
        if (!entityManager.Exists(rootEntity))
        {
            return;
        }

        if (!entityManager.HasBuffer<LinkedEntityGroup>(rootEntity))
        {
            ecb.DestroyEntity(rootEntity);
            return;
        }

        var linkedEntities = entityManager.GetBuffer<LinkedEntityGroup>(rootEntity);
        for (var index = 0; index < linkedEntities.Length; index++)
        {
            var linkedEntity = linkedEntities[index].Value;
            if (entityManager.Exists(linkedEntity))
            {
                ecb.DestroyEntity(linkedEntity);
            }
        }
    }
}
#endif
