#if FANTASY_UNITY
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using Unity.Mathematics;
using Unity.Scenes;

/// <summary>根据服务端掉落快照创建、更新和清理经验/金币显示实体。</summary>
[UpdateInGroup(typeof(SceneSystemGroup), OrderLast = true)]
public partial struct NetworkLootDisplaySystem : ISystem
{
    private double nextWarningTime;

    /// <summary>等待网络桥接创建掉落快照容器。</summary>
    public void OnCreate(ref SystemState state) => state.RequireForUpdate<NetworkLootSnapshotState>();

    /// <summary>应用当前房间的完整掉落列表，列表中消失的 ID 会被销毁。</summary>
    public void OnUpdate(ref SystemState state)
    {
        var em = state.EntityManager;
        if (!SystemAPI.TryGetSingletonEntity<NetworkLootSnapshotState>(out var snapshotEntity) ||
            !em.HasBuffer<NetworkLootDrop>(snapshotEntity))
        {
            return;
        }

        var meta = em.GetComponentData<NetworkLootSnapshotState>(snapshotEntity);
        var drops = em.GetBuffer<NetworkLootDrop>(snapshotEntity);
        var pickedEvents = em.GetBuffer<NetworkLootPickedEvent>(snapshotEntity);
        var ecb = new EntityCommandBuffer(state.WorldUpdateAllocator);
        // DynamicBuffer 可能因为同一实体上的另一个 Buffer 被修改而失效。
        // 先复制所有网络数据，之后只读 NativeList，避免 ECS 安全句柄跨越结构变化。
        using var snapshotDrops = new NativeList<NetworkLootDrop>(math.max(1, drops.Length), Allocator.Temp);
        foreach (var drop in drops)
        {
            snapshotDrops.Add(drop);
        }

        using var pendingPicked = new NativeList<NetworkLootPickedEvent>(
            math.max(1, pickedEvents.Length), Allocator.Temp);
        foreach (var picked in pickedEvents)
        {
            pendingPicked.Add(picked);
        }
        pickedEvents.Clear();

        var dropCount = snapshotDrops.Length;
        using var animating = new NativeHashSet<long>(math.max(1, pendingPicked.Length), Allocator.Temp);
        using var existing = new NativeHashMap<long, Entity>(math.max(1, snapshotDrops.Length), Allocator.Temp);
        foreach (var (visual, entity) in SystemAPI.Query<RefRO<NetworkLootVisual>>()
                     .WithAll<NetworkLootTag>().WithEntityAccess())
        {
            existing.TryAdd(visual.ValueRO.DropId, entity);
        }

        // 事件比下一份完整快照更早到达；先给对应的掉落物挂上拾取动画。
        // 如果目标玩家实体还在异步生成，事件暂时保留，下一帧继续尝试。
        for (var index = pendingPicked.Length - 1; index >= 0; index--)
        {
            var picked = pendingPicked[index];
            if (!existing.TryGetValue(picked.DropId, out var visualEntity) ||
                !NetworkLootUtility.TryFindPlayer(em, picked.RoomPlayerId, out _))
            {
                pickedEvents.Add(picked);
                UnityEngine.Debug.LogWarning(
                    $"[FantasyNetLoot] 拾取事件等待显示实体或拾取者: " +
                    $"DropId={picked.DropId}, RoomPlayerId={picked.RoomPlayerId}");
                continue;
            }

            animating.Add(picked.DropId);
            var animation = new NetworkLootPickupAnimation
            {
                RoomPlayerId = picked.RoomPlayerId,
                RemainingSeconds = 0.35f
            };
            if (em.HasComponent<NetworkLootPickupAnimation>(visualEntity))
            {
                ecb.SetComponent(visualEntity, animation);
            }
            else
            {
                ecb.AddComponent(visualEntity, animation);
            }
            if (em.HasComponent<NetworkLootMissingSnapshot>(visualEntity))
            {
                ecb.RemoveComponent<NetworkLootMissingSnapshot>(visualEntity);
            }
            UnityEngine.Debug.Log(
                $"[FantasyNetLoot] 开始播放拾取表现: DropId={picked.DropId}, " +
                $"RoomPlayerId={picked.RoomPlayerId}");
        }

        using var ids = new NativeHashSet<long>(math.max(1, snapshotDrops.Length), Allocator.Temp);
        foreach (var drop in snapshotDrops)
        {
            if (drop.DropId != 0) ids.Add(drop.DropId);
        }

        foreach (var (visual, entity) in SystemAPI.Query<RefRO<NetworkLootVisual>>()
                     .WithAll<NetworkLootTag>().WithEntityAccess())
        {
            if (!meta.IsValid || meta.RoomId == 0)
            {
                NetworkLootUtility.DestroyLinked(em, ecb, entity);
                continue;
            }

            // 拾取事件和完整快照可能存在网络先后顺序差异。
            // 动画中的物体或刚从快照消失的物体必须暂时保留，给事件一个到达窗口。
            if (animating.Contains(visual.ValueRO.DropId) ||
                em.HasComponent<NetworkLootPickupAnimation>(entity))
            {
                continue;
            }

            if (ids.Contains(visual.ValueRO.DropId))
            {
                if (TryFindSnapshot(snapshotDrops, visual.ValueRO.DropId, out var currentDrop))
                {
                    ApplyAttractionTarget(em, ecb, entity, currentDrop.AttractedRoomPlayerId);
                }

                if (em.HasComponent<NetworkLootMissingSnapshot>(entity))
                {
                    ecb.RemoveComponent<NetworkLootMissingSnapshot>(entity);
                }
                continue;
            }

            if (!em.HasComponent<NetworkLootMissingSnapshot>(entity))
            {
                ecb.AddComponent(entity, new NetworkLootMissingSnapshot
                {
                    RemainingSeconds = 1f
                });
            }
            else
            {
                var missing = em.GetComponentData<NetworkLootMissingSnapshot>(entity);
                missing.RemainingSeconds -= SystemAPI.Time.DeltaTime;
                if (missing.RemainingSeconds <= 0f)
                {
                    NetworkLootUtility.DestroyLinked(em, ecb, entity);
                }
                else
                {
                    ecb.SetComponent(entity, missing);
                }
            }
        }

        // 只有快照确实包含掉落时才查找预制体；同一帧每种类型最多查找一次。
        var hasExperiencePrefab = false;
        var hasGoldPrefab = false;
        var experiencePrefab = Entity.Null;
        var goldPrefab = Entity.Null;
        if (dropCount > 0)
        {
            hasExperiencePrefab = TryFindPrefab(em, 1, out experiencePrefab);
            hasGoldPrefab = TryFindPrefab(em, 2, out goldPrefab);
        }
        using var pending = new NativeList<NetworkLootDrop>(Allocator.Temp);
        foreach (var drop in snapshotDrops)
        {
            if (drop.DropId == 0 || existing.ContainsKey(drop.DropId)) continue;
            if ((drop.Type == 2 && hasGoldPrefab) || (drop.Type != 2 && hasExperiencePrefab))
            {
                pending.Add(drop);
            }
        }

        var spawnedCount = 0;
        for (var i = 0; i < pending.Length; i++)
        {
            var prefab = pending[i].Type == 2 ? goldPrefab : experiencePrefab;
            CreateDisplay(em, ecb, prefab, pending[i]);
            spawnedCount++;
        }

        ecb.Playback(em);
        if (spawnedCount > 0)
        {
            UnityEngine.Debug.Log($"[FantasyNetLoot] 掉落显示实体已生成: Count={spawnedCount}");
        }
        else if (dropCount > 0 && UnityEngine.Time.unscaledTimeAsDouble >= nextWarningTime)
        {
            nextWarningTime = UnityEngine.Time.unscaledTimeAsDouble + 2d;
            UnityEngine.Debug.LogWarning(
                $"[FantasyNetLoot] 收到 {dropCount} 个掉落，但当前 ECS World 找不到对应掉落预制体；" +
                "请确认 EntityScene 已重新烘焙并包含敌人掉落预制体。");
        }
    }

    /// <summary>从敌人预制体注册表找到经验球或金币预制体。</summary>
    private static bool TryFindPrefab(EntityManager em, int type, out Entity prefab)
    {
        prefab = Entity.Null;
        // 优先读取波次配置烘焙的独立掉落注册表；它不依赖场上是否还存在敌人。
        using var registryQuery = em.CreateEntityQuery(ComponentType.ReadOnly<EnemyWaveData>(),
            ComponentType.ReadOnly<NetworkLootPrefabReference>());
        if (!registryQuery.IsEmpty)
        {
            var registry = em.GetBuffer<NetworkLootPrefabReference>(registryQuery.GetSingletonEntity());
            foreach (var entry in registry)
            {
                prefab = type == 2 ? entry.GoldPrefab : entry.ExperiencePrefab;
                if (prefab != Entity.Null && em.Exists(prefab)) return true;
            }
        }

        // 兼容旧烘焙数据：直接扫描包含掉落配置的 Prefab 实体。
        using var query = em.CreateEntityQuery(new EntityQueryDesc
        {
            All = new[] { ComponentType.ReadOnly<EnemyExperienceDropData>() },
            Options = EntityQueryOptions.IncludePrefab
        });
        using var entities = query.ToEntityArray(Allocator.Temp);
        foreach (var entity in entities)
        {
            var data = em.GetComponentData<EnemyExperienceDropData>(entity);
            prefab = type == 2 ? data.GoldCoinPrefab : data.ExpBallPrefab;
            if (prefab != Entity.Null && em.Exists(prefab)) return true;
        }

        // 最后兼容只有敌人注册表、但没有独立掉落注册表的旧 SubScene。
        using var enemyRegistryQuery = em.CreateEntityQuery(
            ComponentType.ReadOnly<EnemyWaveData>(),
            ComponentType.ReadOnly<NetworkEnemyPrefabReference>());
        if (!enemyRegistryQuery.IsEmpty)
        {
            var registry = em.GetBuffer<NetworkEnemyPrefabReference>(enemyRegistryQuery.GetSingletonEntity());
            foreach (var entry in registry)
            {
                if (!em.Exists(entry.Prefab) || !em.HasComponent<EnemyExperienceDropData>(entry.Prefab))
                {
                    continue;
                }

                var data = em.GetComponentData<EnemyExperienceDropData>(entry.Prefab);
                prefab = type == 2 ? data.GoldCoinPrefab : data.ExpBallPrefab;
                if (prefab != Entity.Null && em.Exists(prefab)) return true;
            }
        }

        return false;
    }

    /// <summary>实例化一枚只负责显示的网络掉落实体。</summary>
    private static void CreateDisplay(EntityManager em, EntityCommandBuffer ecb, Entity prefab,
        NetworkLootDrop drop)
    {
        var entity = ecb.Instantiate(prefab);
        var transform = em.GetComponentData<LocalTransform>(prefab);
        transform.Position = drop.Position;
        transform.Position.y += NetworkLootPresentationConstants.CenterHeightAboveGround;
        ecb.SetComponent(entity, transform);
        RemoveIfPresent<ExperienceOrbValue>(em, ecb, entity, prefab);
        RemoveIfPresent<GoldOrbValue>(em, ecb, entity, prefab);
        RemoveIfPresent<DestroyEntityFlag>(em, ecb, entity, prefab);
        RemoveIfPresent<NetworkLootPickupCooldown>(em, ecb, entity, prefab);
        RemoveIfPresent<NetworkLootMissingSnapshot>(em, ecb, entity, prefab);
        ecb.AddComponent(entity, new NetworkLootTag());
        ecb.AddComponent(entity, new NetworkLootVisual
        {
            DropId = drop.DropId,
            Type = drop.Type,
            Value = drop.Value
        });
        if (drop.AttractedRoomPlayerId != 0)
        {
            ecb.AddComponent(entity, new NetworkLootAttractedTo
            {
                RoomPlayerId = drop.AttractedRoomPlayerId
            });
        }
        ecb.SetName(entity, $"Loot_Remote_{drop.DropId}");
    }

    /// <summary>把服务端本 Tick 选定的吸附目标写入掉落实体。</summary>
    private static void ApplyAttractionTarget(EntityManager em, EntityCommandBuffer ecb,
        Entity entity, long roomPlayerId)
    {
        if (roomPlayerId == 0)
        {
            if (em.HasComponent<NetworkLootAttractedTo>(entity))
            {
                ecb.RemoveComponent<NetworkLootAttractedTo>(entity);
            }

            return;
        }

        var target = new NetworkLootAttractedTo { RoomPlayerId = roomPlayerId };
        if (em.HasComponent<NetworkLootAttractedTo>(entity))
        {
            ecb.SetComponent(entity, target);
        }
        else
        {
            ecb.AddComponent(entity, target);
        }
    }

    /// <summary>在当前掉落快照中查找指定掉落物。</summary>
    private static bool TryFindSnapshot(NativeList<NetworkLootDrop> drops, long dropId,
        out NetworkLootDrop result)
    {
        foreach (var drop in drops)
        {
            if (drop.DropId == dropId)
            {
                result = drop;
                return true;
            }
        }

        result = default;
        return false;
    }

    /// <summary>避免预制体带有单机掉落组件时重复执行本地逻辑。</summary>
    private static void RemoveIfPresent<T>(EntityManager em, EntityCommandBuffer ecb,
        Entity entity, Entity prefab) where T : unmanaged, IComponentData
    {
        if (em.HasComponent<T>(prefab)) ecb.RemoveComponent<T>(entity);
    }

}
#endif
