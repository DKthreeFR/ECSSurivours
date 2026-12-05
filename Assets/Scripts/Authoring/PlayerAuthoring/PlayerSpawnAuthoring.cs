using Unity.Collections;
using System.Collections.Generic;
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

/// <summary>
/// 服务器确认或单机选择后的角色稳定 ID。
/// 客户端表现层只读取该值加载模型，不参与 ECS 玩法计算。
/// </summary>
public struct PlayerCharacterId : IComponentData
{
    public FixedString64Bytes Value;
}

/// <summary>标记由通用 PlayerCore 生成的逻辑实体，供表现迁移阶段隐藏旧 ECS 网格。</summary>
public struct PlayerCoreTag : IComponentData
{
}

/// <summary>旧核心预制体的渲染子实体已隐藏，避免与 GameObject 外观重复显示。</summary>
public struct PlayerCoreRenderHidden : IComponentData
{
}

// 记录一个待生成的玩家实体预制体。
// 该组件只存在于 SubScene 中的生成配置实体，不是玩家实体本身。
public struct PlayerSpawnRequest : IComponentData
{
    public float3 SpawnPosition;
}

/// <summary>合法角色列表；所有角色共用一个异步加载的 PlayerCore。</summary>
public struct PlayerPrefabOption : IBufferElementData
{
    public FixedString64Bytes CharacterId;
}

/// <summary>校验角色身份，并取得生成配置持有的公共核心预制体。</summary>
public static class PlayerPrefabUtility
{
    public static bool TryGetPrefabRoot(EntityManager manager, Entity config,
        FixedString64Bytes characterId, out Entity prefabRoot)
    {
        prefabRoot = Entity.Null;
        if (!manager.HasComponent<PrefabLoadResult>(config)) return false;
        foreach (var option in manager.GetBuffer<PlayerPrefabOption>(config))
        {
            if (option.CharacterId != characterId) continue;
            prefabRoot = manager.GetComponentData<PrefabLoadResult>(config).PrefabRoot;
            return prefabRoot != Entity.Null && manager.Exists(prefabRoot);
        }
        return false;
    }
}

/// <summary>武器类型，用于在运行时选择对应的 ECS 组件。</summary>
public enum PlayerWeaponOptionType : byte
{
    Straight = 0,
    Circle = 1,
    Area = 2,
    Shotgun = 3,
}

/// <summary>
/// 武器 SO 转成的运行时纯数据。
/// 生成系统只读取这些值，不在运行时访问 ScriptableObject。
/// </summary>
public struct PlayerWeaponOption : IBufferElementData
{
    public FixedString64Bytes WeaponId;
    public PlayerWeaponOptionType Type;
    public Entity BulletPrefab;
    public float Cooldown;
    public float3 DetectionSize;
    public float MoveSpeed;
    public int AttackDamage;
    public float RotationSpeed;
    public float OrbitDistance;
    public int OrbitCount;
    public float AttackRange;
}
#endregion

#region Baker阶段
// 放在游戏 SubScene 中的玩家生成配置。
// 玩家本体不再直接放进 SubScene；进入游戏后由 PlayerSpawnSystem 实例化。
public sealed class PlayerSpawnAuthoring : MonoBehaviour
{
    [Header("通用 PlayerCore ECS 预制体")]
    [Tooltip("只保留移动、血量、碰撞、武器等逻辑组件，不能包含角色模型。")]
    public GameObject PlayerCorePrefab;

    [Header("可选角色数据")]
    [Tooltip("只读取每项 PlayerAuthoring 的 CharacterId；它们的模型不会再被烘焙为 ECS 实体。")]
    public List<PlayerAuthoring> SelectableCharacters = new List<PlayerAuthoring>();

    [Header("可选初始武器卡（会烘焙为 ECS 运行数据）")]
    public List<UpgradeCardDefinition> SelectableWeaponCards = new List<UpgradeCardDefinition>();

    [Header("出生点")]
    public Transform SpawnPoint;

    private sealed class Baker : Baker<PlayerSpawnAuthoring>
    {
        public override void Bake(PlayerSpawnAuthoring authoring)
        {
            var entity = GetEntity(TransformUsageFlags.None);
            if (authoring.PlayerCorePrefab == null)
            {
                Debug.LogError("PlayerSpawnAuthoring 必须配置通用 PlayerCore ECS 预制体。", authoring);
                return;
            }

            if (authoring.SelectableCharacters == null || authoring.SelectableCharacters.Count == 0)
            {
                Debug.LogError("PlayerSpawnAuthoring 至少需要配置一个可选角色数据。", authoring);
                return;
            }

            AddComponent(entity, new PlayerSpawnRequest
            {
                SpawnPosition = authoring.SpawnPoint == null
                    ? authoring.transform.position
                    : authoring.SpawnPoint.position,
            });

            var playerOptions = AddBuffer<PlayerPrefabOption>(entity);
            // 请求由生成配置持有，SubScene 卸载后由 Entities 释放预制体引用。
            AddComponent(entity, new RequestEntityPrefabLoaded
            {
                Prefab = new EntityPrefabReference(GetPrefabGuid(authoring.PlayerCorePrefab)),
            });
            foreach (var character in authoring.SelectableCharacters)
            {
                AddPlayerPrefabOption(character, playerOptions, authoring);
            }

            var weaponOptions = AddBuffer<PlayerWeaponOption>(entity);
            foreach (var card in authoring.SelectableWeaponCards)
            {
                if (!TryBakeWeaponOption(card, out var option)) continue;
                weaponOptions.Add(option);
            }
        }

        /// <summary>
        /// 从角色数据登记稳定 ID，保留单机选择索引顺序和联机身份校验。
        /// 角色模型仍由表现层加载，不参与核心实体烘焙。
        /// </summary>
        private void AddPlayerPrefabOption(
            PlayerAuthoring character,
            DynamicBuffer<PlayerPrefabOption> options,
            PlayerSpawnAuthoring authoring)
        {
            if (character == null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(character.CharacterId))
            {
                Debug.LogError(
                    "PlayerSpawnAuthoring 的角色数据缺少 CharacterId。",
                    authoring);
                return;
            }

            var characterId = new FixedString64Bytes(character.CharacterId);
            for (var index = 0; index < options.Length; index++)
            {
                if (options[index].CharacterId == characterId)
                {
                    Debug.LogError($"PlayerSpawnAuthoring 存在重复 CharacterId: {character.CharacterId}", authoring);
                    return;
                }
            }

            options.Add(new PlayerPrefabOption { CharacterId = characterId });
        }

        /// <summary>
        /// 从 ECS 预制体资源路径取得 GUID，供 EntityPrefabReference 使用。
        /// Baker 只在 Unity 编辑器中执行，因此 AssetDatabase 不会进入运行时包。
        /// </summary>
        private static Unity.Entities.Hash128 GetPrefabGuid(GameObject prefab)
        {
#if UNITY_EDITOR
            var assetPath = UnityEditor.AssetDatabase.GetAssetPath(prefab);
            if (string.IsNullOrWhiteSpace(assetPath))
            {
                return default;
            }

            // AssetDatabase 返回 UnityEditor.GUID，转换成 Entities 所需的 Hash128。
            return new Unity.Entities.Hash128(
                UnityEditor.AssetDatabase.AssetPathToGUID(assetPath));
#else
            return default;
#endif
        }

        /// <summary>把武器卡的 SO 参数转成可放进 ECS Buffer 的结构体。</summary>
        private bool TryBakeWeaponOption(UpgradeCardDefinition card, out PlayerWeaponOption option)
        {
            option = default;
            if (card == null || card.EffectType != UpgradeCardEffectType.Weapon || card.WeaponDefinition == null ||
                card.WeaponDefinition.BulletAuthoring == null)
            {
                return false;
            }

            // ScriptableObject 使用 string，ECS Buffer 不能保存托管字符串，烘焙时转换成固定长度字符串。
            option.WeaponId = new FixedString64Bytes(card.WeaponDefinition.WeaponId ?? string.Empty);
            option.BulletPrefab = Entity.Null;
            option.BulletPrefab = GetEntity(card.WeaponDefinition.BulletAuthoring.gameObject, TransformUsageFlags.Dynamic);
            switch (card.WeaponDefinition)
            {
                case ShotgunWeaponDefinitionSO shotgun:
                    option.Type = PlayerWeaponOptionType.Shotgun;
                    option.Cooldown = Mathf.Max(0f, shotgun.WeaponCooldown);
                    option.DetectionSize = new float3(Mathf.Max(0f, shotgun.WeaponDetectionSize));
                    option.MoveSpeed = Mathf.Max(0f, shotgun.BulletMoveSpeed);
                    option.AttackDamage = Mathf.Max(0, shotgun.BulletAttackDamage);
                    return true;
                case StraightBulletWeaponDefinitionSO straight:
                    option.Type = PlayerWeaponOptionType.Straight;
                    option.Cooldown = Mathf.Max(0f, straight.WeaponCooldown);
                    option.DetectionSize = new float3(Mathf.Max(0f, straight.WeaponDetectionSize));
                    option.MoveSpeed = Mathf.Max(0f, straight.BulletMoveSpeed);
                    option.AttackDamage = Mathf.Max(0, straight.BulletAttackDamage);
                    return true;
                case CircleBulletWeaponDefinitionSO circle:
                    option.Type = PlayerWeaponOptionType.Circle;
                    option.AttackDamage = Mathf.Max(0, circle.BulletAttackDamage);
                    option.RotationSpeed = Mathf.Max(0f, circle.WeaponRotationSpeed);
                    option.OrbitDistance = Mathf.Max(0f, circle.WeaponOrbitDistance);
                    option.OrbitCount = Mathf.Max(1, circle.WeaponOrbitCount);
                    return true;
                case AreaBulletWeaponDefinitionSO area:
                    option.Type = PlayerWeaponOptionType.Area;
                    option.AttackDamage = Mathf.Max(0, area.AttackDamage);
                    option.Cooldown = Mathf.Max(0.01f, area.AttackCooldown);
                    option.AttackRange = Mathf.Max(0f, area.AttackRange);
                    return true;
                default:
                    return false;
            }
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
    // 返回主界面期间暂停动态玩家相关的初始化，避免退出流程又为旧实体排队 ECB。
    public static bool RuntimeCleanupRequested { get; private set; }

    /// <summary>
    /// 每轮 PlayMode 开始时清除上一次异常退出可能留下的静态退出标记。
    /// 关闭 Domain Reload 时这个重置尤其必要，否则下一局会一直跳过本地玩家生成。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeCleanupState()
    {
        RuntimeCleanupRequested = false;
    }

    /// <summary>标记当前正在退出游戏场景；等待已有 ECB 播放后再销毁玩家。</summary>
    public static void BeginRuntimeCleanup()
    {
        RuntimeCleanupRequested = true;
    }

    /// <summary>进入新一局前解除退出状态，允许本地玩家重新生成。</summary>
    public static void EndRuntimeCleanup()
    {
        RuntimeCleanupRequested = false;
    }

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
        using var entitiesToDestroy = new NativeList<Entity>(Allocator.Temp);

        // 本地玩家仍然通过 PlayerTag + LocalPlayerTag 查询，避免误删场景中的其他实体。
        using (var localQuery = entityManager.CreateEntityQuery(
                   ComponentType.ReadOnly<PlayerTag>(),
                   ComponentType.ReadOnly<LocalPlayerTag>()))
        {
            CollectLinkedEntities(entityManager, localQuery, entitiesToDestroy);
        }

        // 远端根实体没有 PlayerTag，因此单独按 RemotePlayerTag 查询清理。
        using (var remoteQuery = entityManager.CreateEntityQuery(
                   ComponentType.ReadOnly<RemotePlayerTag>()))
        {
            CollectLinkedEntities(entityManager, remoteQuery, entitiesToDestroy);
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

    /// <summary>
    /// 将查询到的运行时玩家根实体及其 LinkedEntityGroup 子实体加入待销毁列表。
    /// 玩家预制体可能包含多个 ECS 子实体，只销毁根实体会留下子实体和物理资源。
    /// </summary>
    private static void CollectLinkedEntities(
        EntityManager entityManager,
        EntityQuery query,
        NativeList<Entity> entitiesToDestroy)
    {
        using var players = query.ToEntityArray(Allocator.Temp);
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
            else if (!entitiesToDestroy.Contains(player))
            {
                entitiesToDestroy.Add(player);
            }
        }
    }

    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<PlayerSpawnRequest>();
    }

    public void OnUpdate(ref SystemState state)
    {
        if (RuntimeCleanupRequested)
        {
            return;
        }

        var ecb = new EntityCommandBuffer(state.WorldUpdateAllocator);

        // 单机阶段必须保持唯一 PlayerTag，避免现有输入、波次和 UI 系统的单例查询失效。
        if (SystemAPI.TryGetSingletonEntity<LocalPlayerTag>(out _))
        {
            ecb.Playback(state.EntityManager);
            return;
        }

        foreach (var (request, requestEntity) in
                 SystemAPI.Query<RefRO<PlayerSpawnRequest>>()
                     .WithEntityAccess())
        {
            var characterId = ResolveLocalCharacterId(ref state, requestEntity);
            if (!PlayerPrefabUtility.TryGetPrefabRoot(
                    state.EntityManager, requestEntity,
                    new FixedString64Bytes(characterId),
                    out var prefabRoot) ||
                !state.EntityManager.Exists(prefabRoot))
            {
                continue;
            }

            var player = ecb.Instantiate(prefabRoot);
            ecb.SetName(player, "Player_Local");
            ecb.AddComponent(player, new PlayerCharacterId
            {
                Value = new FixedString64Bytes(characterId),
            });
            ecb.AddComponent<PlayerCoreTag>(player);
            if (state.EntityManager.HasComponent<LocalTransform>(prefabRoot))
            {
                var transform = state.EntityManager.GetComponentData<LocalTransform>(prefabRoot);
                transform.Position = request.ValueRO.SpawnPosition;
                ecb.SetComponent(player, transform);
            }

            ecb.AddComponent<LocalPlayerTag>(player);
            ecb.AddComponent<PlayerSettlementInputState>(player);
            ApplySelectedWeapon(ref state, ecb, player, requestEntity, prefabRoot,
                ResolveLocalWeaponId(ref state));
            break;
        }

        ecb.Playback(state.EntityManager);
    }

    /// <summary>
    /// 用已确认的本地武器 ID 覆盖角色预制体烘焙的默认武器。
    /// 单机 ID 来自选择场景；联机 ID 来自服务端广播的成员快照。
    /// </summary>
    private static void ApplySelectedWeapon(
        ref SystemState state,
        EntityCommandBuffer ecb,
        Entity player,
        Entity requestEntity,
        Entity prefabRoot,
        string selectedWeaponId)
    {
        if (string.IsNullOrEmpty(selectedWeaponId) ||
            !state.EntityManager.HasBuffer<PlayerWeaponOption>(requestEntity))
        {
            return;
        }

        var options = state.EntityManager.GetBuffer<PlayerWeaponOption>(requestEntity);
        for (var index = 0; index < options.Length; index++)
        {
            var option = options[index];
            if (option.WeaponId.ToString() != selectedWeaponId) continue;

            RemoveOtherWeaponComponents(ref state, ecb, player, prefabRoot, option.Type);
            switch (option.Type)
            {
                case PlayerWeaponOptionType.Shotgun:
                {
                    var shotgun = WeaponRuntimeUtility.Shotgun(option.WeaponId, option.BulletPrefab,
                        option.Cooldown, option.DetectionSize, option.MoveSpeed, option.AttackDamage);
                    if (state.EntityManager.HasComponent<ShotgunWeapon>(prefabRoot)) ecb.SetComponent(player, shotgun);
                    else ecb.AddComponent(player, shotgun);
                    if (!state.EntityManager.HasComponent<ShotgunWeaponCooldown>(prefabRoot))
                        ecb.AddComponent<ShotgunWeaponCooldown>(player);
                    break;
                }
                case PlayerWeaponOptionType.Straight:
                {
                    var straight = WeaponRuntimeUtility.Straight(option.WeaponId, option.BulletPrefab,
                        option.Cooldown, option.DetectionSize, option.MoveSpeed, option.AttackDamage);
                    if (state.EntityManager.HasComponent<StraightBulletWeapon>(prefabRoot)) ecb.SetComponent(player, straight);
                    else ecb.AddComponent(player, straight);
                    if (!state.EntityManager.HasComponent<StraightBulletWeaponCooldown>(prefabRoot))
                        ecb.AddComponent<StraightBulletWeaponCooldown>(player);
                    break;
                }
                case PlayerWeaponOptionType.Circle:
                {
                    var circle = WeaponRuntimeUtility.Circle(option.WeaponId, option.BulletPrefab,
                        option.AttackDamage, option.RotationSpeed, option.OrbitDistance, option.OrbitCount);
                    if (state.EntityManager.HasComponent<CircleBulletWeapon>(prefabRoot)) ecb.SetComponent(player, circle);
                    else ecb.AddComponent(player, circle);
                    if (!state.EntityManager.HasBuffer<CircleBulletWeaponOrbitReference>(prefabRoot))
                        ecb.AddBuffer<CircleBulletWeaponOrbitReference>(player);
                    break;
                }
                case PlayerWeaponOptionType.Area:
                {
                    var area = WeaponRuntimeUtility.Area(option.WeaponId, option.BulletPrefab,
                        option.AttackDamage, option.Cooldown, option.AttackRange);
                    if (state.EntityManager.HasComponent<AreaBulletWeapon>(prefabRoot)) ecb.SetComponent(player, area);
                    else ecb.AddComponent(player, area);
                    var areaReference = new AreaBulletWeaponReference { AreaEntity = Entity.Null };
                    if (state.EntityManager.HasComponent<AreaBulletWeaponReference>(prefabRoot)) ecb.SetComponent(player, areaReference);
                    else ecb.AddComponent(player, areaReference);
                    if (!state.EntityManager.HasComponent<AreaBulletWeaponCooldown>(prefabRoot))
                        ecb.AddComponent<AreaBulletWeaponCooldown>(player);
                    break;
                }
            }

            // 初始武器也属于玩家已拥有卡牌，商店背包需要在第一帧就显示它。
            if (state.EntityManager.HasBuffer<PlayerOwnedCard>(prefabRoot) &&
                PlayerOwnedCardUtility.TryGetInitialWeaponRecord(
                    prefabRoot,
                    selectedWeaponId,
                    state.EntityManager,
                    out var ownedWeapon))
            {
                ecb.AppendToBuffer(player, ownedWeapon);
            }
            return;
        }
    }

    /// <summary>
    /// 读取服务端已经确认的本地角色 ID；未进入联机对局时回退到单机选择索引。
    /// 它只做“网络数据到 ECS 预制体”的映射，不自行决定角色，也不会修改服务端状态。
    /// </summary>
    private string ResolveLocalCharacterId(ref SystemState state, Entity requestEntity)
    {
        if (SystemAPI.TryGetSingletonEntity<NetworkRoomMembersState>(out var membersEntity) &&
            state.EntityManager.GetComponentData<NetworkRoomMembersState>(membersEntity).IsValid &&
            state.EntityManager.HasBuffer<NetworkRoomMember>(membersEntity))
        {
            var members = state.EntityManager.GetBuffer<NetworkRoomMember>(membersEntity);
            for (var index = 0; index < members.Length; index++)
            {
                if (members[index].IsLocal && !members[index].CharacterId.IsEmpty)
                {
                    return members[index].CharacterId.ToString();
                }
            }

            // 联机对局已经存在有效成员快照，却尚未出现自己的配置时必须等待。
            // 此时回退到单机下标会让首帧生成错误角色，之后也无法安全替换。
            return string.Empty;
        }

        if (state.EntityManager.HasBuffer<PlayerPrefabOption>(requestEntity))
        {
            var options = state.EntityManager.GetBuffer<PlayerPrefabOption>(requestEntity);
            if (options.Length > 0)
            {
                var index = math.clamp(SinglePlayerSelectionState.CharacterIndex, 0, options.Length - 1);
                return options[index].CharacterId.ToString();
            }
        }

        return string.Empty;
    }

    /// <summary>优先读取服务端确认的本地武器 ID；单机时读取选择场景保存的武器 ID。</summary>
    private string ResolveLocalWeaponId(ref SystemState state)
    {
        if (SystemAPI.TryGetSingletonEntity<NetworkRoomMembersState>(out var membersEntity) &&
            state.EntityManager.GetComponentData<NetworkRoomMembersState>(membersEntity).IsValid &&
            state.EntityManager.HasBuffer<NetworkRoomMember>(membersEntity))
        {
            var members = state.EntityManager.GetBuffer<NetworkRoomMember>(membersEntity);
            for (var index = 0; index < members.Length; index++)
            {
                if (members[index].IsLocal && !members[index].WeaponId.IsEmpty)
                {
                    return members[index].WeaponId.ToString();
                }
            }

            // 同上：有效的联机成员快照没有本地武器时不借用单机状态。
            return string.Empty;
        }

        return SinglePlayerSelectionState.WeaponId;
    }

    /// <summary>移除非本次选择武器的默认组件，避免同一玩家拥有两把初始武器。</summary>
    private static void RemoveOtherWeaponComponents(
        ref SystemState state,
        EntityCommandBuffer ecb,
        Entity player,
        Entity prefabRoot,
        PlayerWeaponOptionType selectedType)
    {
        var entityManager = state.EntityManager;
        if (selectedType != PlayerWeaponOptionType.Shotgun)
        {
            if (entityManager.HasComponent<ShotgunWeapon>(prefabRoot)) ecb.RemoveComponent<ShotgunWeapon>(player);
            if (entityManager.HasComponent<ShotgunWeaponCooldown>(prefabRoot)) ecb.RemoveComponent<ShotgunWeaponCooldown>(player);
        }
        if (selectedType != PlayerWeaponOptionType.Straight)
        {
            if (entityManager.HasComponent<StraightBulletWeapon>(prefabRoot)) ecb.RemoveComponent<StraightBulletWeapon>(player);
            if (entityManager.HasComponent<StraightBulletWeaponCooldown>(prefabRoot)) ecb.RemoveComponent<StraightBulletWeaponCooldown>(player);
        }
        if (selectedType != PlayerWeaponOptionType.Circle)
        {
            if (entityManager.HasComponent<CircleBulletWeapon>(prefabRoot)) ecb.RemoveComponent<CircleBulletWeapon>(player);
            if (entityManager.HasBuffer<CircleBulletWeaponOrbitReference>(prefabRoot)) ecb.RemoveComponent<CircleBulletWeaponOrbitReference>(player);
        }
        if (selectedType != PlayerWeaponOptionType.Area)
        {
            if (entityManager.HasComponent<AreaBulletWeapon>(prefabRoot)) ecb.RemoveComponent<AreaBulletWeapon>(player);
            if (entityManager.HasComponent<AreaBulletWeaponReference>(prefabRoot)) ecb.RemoveComponent<AreaBulletWeaponReference>(player);
            if (entityManager.HasComponent<AreaBulletWeaponCooldown>(prefabRoot)) ecb.RemoveComponent<AreaBulletWeaponCooldown>(player);
        }
    }

}
#endregion
