using Unity.Collections;
using Unity.Entities;
using Unity.Entities.Serialization;
using Unity.Scenes;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

#region 组件
// 本地/远程玩家都可以复用的身份标记。
// 当前单机阶段只生成一个 LocalPlayer；联机阶段可以为远程实体添加 RemotePlayer。
public struct LocalPlayerTag : IComponentData
{
}

public struct RemotePlayerTag : IComponentData
{
}

// 记录一个待生成的玩家实体预制体。
// 该组件只存在于 SubScene 中的生成配置实体，不是玩家实体本身。
public struct PlayerSpawnRequest : IComponentData
{
    public EntityPrefabReference PrefabReference;
    public float3 SpawnPosition;
}
#endregion

#region Baker阶段
// 放在游戏 SubScene 中的玩家生成配置。
// 玩家本体不再直接放进 SubScene；进入游戏后由 PlayerSpawnSystem 实例化。
public sealed class PlayerSpawnAuthoring : MonoBehaviour
{
    [Header("玩家 ECS 预制体")]
    [Tooltip("拖入 Player.prefab。该预制体必须包含 PlayerAuthoring、CharacterAuthoring 等 Baker。")]
    public GameObject PlayerPrefab;

    [Header("出生点")]
    public Transform SpawnPoint;

    private sealed class Baker : Baker<PlayerSpawnAuthoring>
    {
        public override void Bake(PlayerSpawnAuthoring authoring)
        {
            var entity = GetEntity(TransformUsageFlags.None);
            if (authoring.PlayerPrefab == null)
            {
                Debug.LogError("PlayerSpawnAuthoring 缺少 PlayerPrefab，无法生成玩家。", authoring);
                return;
            }

            // EntityPrefabReference 让 Entities 在运行时加载已烘焙的 ECS 预制体。
            // 这和普通 GameObject Instantiate 不同，不会绕过 Baker，也不会丢失 ECS 组件。
            AddComponent(entity, new PlayerSpawnRequest
            {
                PrefabReference = new EntityPrefabReference(authoring.PlayerPrefab),
                SpawnPosition = authoring.SpawnPoint == null
                    ? authoring.transform.position
                    : authoring.SpawnPoint.position,
            });
        }
    }
}
#endregion

#region System阶段
// 等待 EntityPrefabReference 完成加载后实例化一个本地玩家。
// 生成入口只依赖 ECS，因此后续联机可以增加 SpawnRemotePlayer，而无需重新设计玩家预制体。
[UpdateInGroup(typeof(SceneSystemGroup), OrderLast = true)]
[UpdateAfter(typeof(WeakAssetReferenceLoadingSystem))]
public partial struct PlayerSpawnSystem : ISystem
{
    // 场景切换前由 UIManager 调用，清除上一局由 ECS 动态创建的玩家。
    // 动态实例不属于 GameScene SubScene，不能依赖场景卸载自动销毁。
    public static void DestroyRuntimePlayers()
    {
        var world = World.DefaultGameObjectInjectionWorld;
        if (world == null || !world.IsCreated)
        {
            return;
        }

        var entityManager = world.EntityManager;
        using var query = entityManager.CreateEntityQuery(
            ComponentType.ReadOnly<PlayerTag>(),
            ComponentType.ReadOnly<LocalPlayerTag>());
        using var players = query.ToEntityArray(Allocator.Temp);
        using var entitiesToDestroy = new NativeList<Entity>(Allocator.Temp);

        foreach (var player in players)
        {
            if (!entityManager.Exists(player))
            {
                continue;
            }

            if (entityManager.HasBuffer<LinkedEntityGroup>(player))
            {
                var linkedEntities = entityManager.GetBuffer<LinkedEntityGroup>(player);
                for (var index = 0; index < linkedEntities.Length; index++)
                {
                    var linkedEntity = linkedEntities[index].Value;
                    if (entityManager.Exists(linkedEntity) &&
                        !entitiesToDestroy.Contains(linkedEntity))
                    {
                        entitiesToDestroy.Add(linkedEntity);
                    }
                }
            }
            else
            {
                entitiesToDestroy.Add(player);
            }
        }

        for (var index = 0; index < entitiesToDestroy.Length; index++)
        {
            var entity = entitiesToDestroy[index];
            if (entityManager.Exists(entity))
            {
                entityManager.DestroyEntity(entity);
            }
        }
    }

    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<PlayerSpawnRequest>();
    }

    public void OnUpdate(ref SystemState state)
    {
        var ecb = new EntityCommandBuffer(state.WorldUpdateAllocator);

        // 第一次看到生成配置时，向 Entities 的弱引用加载系统提交加载请求。
        // PlayerSpawnRequest 只保存引用本身，PrefabLoadResult 会在异步加载完成后回写到同一个实体。
        foreach (var (_, requestEntity) in
                 SystemAPI.Query<RefRO<PlayerSpawnRequest>>()
                     .WithNone<RequestEntityPrefabLoaded, PrefabLoadResult>()
                     .WithEntityAccess())
        {
            var request = state.EntityManager.GetComponentData<PlayerSpawnRequest>(requestEntity);
            if (!request.PrefabReference.IsReferenceValid)
            {
                Debug.LogError("PlayerSpawnRequest 的 EntityPrefabReference 无效，无法加载 Player.prefab。");
                continue;
            }

            ecb.AddComponent(requestEntity, new RequestEntityPrefabLoaded
            {
                Prefab = request.PrefabReference,
            });
        }

        // 单机阶段必须保持唯一 PlayerTag，避免现有输入、波次和 UI 系统的单例查询失效。
        if (SystemAPI.TryGetSingletonEntity<LocalPlayerTag>(out _))
        {
            ecb.Playback(state.EntityManager);
            return;
        }

        foreach (var (request, loadResult, requestEntity) in
                 SystemAPI.Query<RefRO<PlayerSpawnRequest>, RefRO<PrefabLoadResult>>()
                     .WithEntityAccess())
        {
            var prefabRoot = loadResult.ValueRO.PrefabRoot;
            if (prefabRoot == Entity.Null || !state.EntityManager.Exists(prefabRoot))
            {
                continue;
            }

            var player = ecb.Instantiate(prefabRoot);
            ecb.SetName(player, "Player_Local");
            if (state.EntityManager.HasComponent<LocalTransform>(prefabRoot))
            {
                var transform = state.EntityManager.GetComponentData<LocalTransform>(prefabRoot);
                transform.Position = request.ValueRO.SpawnPosition;
                ecb.SetComponent(player, transform);
            }

            ecb.AddComponent<LocalPlayerTag>(player);
            // 生成后移除加载请求实体，防止下一帧重复生成。
            ecb.RemoveComponent<RequestEntityPrefabLoaded>(requestEntity);
            ecb.RemoveComponent<PrefabLoadResult>(requestEntity);
            ecb.RemoveComponent<PlayerSpawnRequest>(requestEntity);
            break;
        }

        ecb.Playback(state.EntityManager);
    }
}
#endregion
