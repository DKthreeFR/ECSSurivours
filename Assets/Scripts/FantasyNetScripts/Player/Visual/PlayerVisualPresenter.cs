using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

/// <summary>
/// 将 ECS PlayerCore 映射为普通 GameObject 角色外观。
/// 外观只负责 Animator、模型和特效；移动、生命、碰撞、武器和网络状态仍由实体负责。
/// </summary>
[DefaultExecutionOrder(1000)]
public sealed class PlayerVisualPresenter : MonoBehaviour
{
    private const string CharacterPackageName = "Character";

    private sealed class VisualState
    {
        public string CharacterId;
        public int LoadVersion;
        public GameObject Instance;
        public PlayerNameplateView Nameplate;
        public float3 PositionOffset = new(0f, -1.02f, 0f);
        public quaternion RotationOffset = quaternion.identity;
        public float Scale = 1f;
        public Vector3 BaseScale = Vector3.one;
        public bool LoadFailed;
        public bool HasFollowTransform;
    }

    private static PlayerVisualPresenter instance;
    private readonly Dictionary<Entity, VisualState> visuals = new();
    private readonly HashSet<Entity> livePlayers = new();

    /// <summary>每次进入 PlayMode 重置静态引用，兼容关闭 Domain Reload 的工程设置。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        instance = null;
    }

    /// <summary>首次加载场景后自动准备表现管理器，无需手动放置场景对象。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateRuntimeInstance()
    {
        if (instance != null)
        {
            return;
        }

        var runtimeObject = new GameObject(nameof(PlayerVisualPresenter));
        instance = runtimeObject.AddComponent<PlayerVisualPresenter>();
        DontDestroyOnLoad(runtimeObject);
    }

    private void Update()
    {
        if (!AssetLauncher.IsReady)
        {
            return;
        }

        var world = World.DefaultGameObjectInjectionWorld;
        if (world == null || !world.IsCreated)
        {
            return;
        }

        var entityManager = world.EntityManager;
        using var playerQuery = entityManager.CreateEntityQuery(
            ComponentType.ReadOnly<PlayerCharacterId>(),
            ComponentType.ReadOnly<LocalTransform>());
        using var players = playerQuery.ToEntityArray(Unity.Collections.Allocator.Temp);

        livePlayers.Clear();
        foreach (var player in players)
        {
            livePlayers.Add(player);
            var characterId = entityManager.GetComponentData<PlayerCharacterId>(player).Value.ToString();
            if (string.IsNullOrWhiteSpace(characterId))
            {
                continue;
            }

            if (!visuals.TryGetValue(player, out var visual) || visual.CharacterId != characterId)
            {
                ReleaseVisual(player);
                visual = new VisualState { CharacterId = characterId };
                visuals[player] = visual;
                LoadVisualAsync(player, visual, visual.LoadVersion).Forget();
            }

            if (visual.Instance == null)
            {
                continue;
            }

            UpdateNameplate(entityManager, player, visual.Nameplate);

            var dead = entityManager.HasComponent<CharacterDead>(player) &&
                       entityManager.IsComponentEnabled<CharacterDead>(player);
            if (visual.Instance.activeSelf == dead)
            {
                visual.Instance.SetActive(!dead);
            }

            if (dead)
            {
                // 复活后需要把视觉对象重新吸附到实体当前位置，不能从死亡前的位置慢慢飘过去。
                visual.HasFollowTransform = false;
                continue;
            }

            ApplyTransform(
                visual,
                entityManager.GetComponentData<LocalTransform>(player),
                Time.deltaTime,
                !visual.HasFollowTransform);
            visual.HasFollowTransform = true;
        }

        using var staleEntities = new Unity.Collections.NativeList<Entity>(Unity.Collections.Allocator.Temp);
        foreach (var pair in visuals)
        {
            if (!livePlayers.Contains(pair.Key))
            {
                staleEntities.Add(pair.Key);
            }
        }

        foreach (var staleEntity in staleEntities)
        {
            ReleaseVisual(staleEntity);
        }
    }

    /// <summary>异步读取角色资源；实体已离场或选择已改变时丢弃迟到的加载结果。</summary>
    private async UniTaskVoid LoadVisualAsync(Entity player, VisualState visual, int loadVersion)
    {
        var prefab = await YooAssetManager.LoadAssetAsync<GameObject>(CharacterPackageName, visual.CharacterId);
        if (!visuals.TryGetValue(player, out var current) || current != visual ||
            current.LoadVersion != loadVersion)
        {
            return;
        }

        if (prefab == null)
        {
            visual.LoadFailed = true;
            Debug.LogError($"[PlayerVisual] 角色外观加载失败: {CharacterPackageName}/{visual.CharacterId}");
            return;
        }

        var world = World.DefaultGameObjectInjectionWorld;
        if (world == null || !world.IsCreated || !world.EntityManager.Exists(player))
        {
            return;
        }

        visual.Instance = Instantiate(prefab, transform);
        visual.Instance.name = $"PlayerVisual_{visual.CharacterId}_{player.Index}";

        // 名字牌属于普通 GameObject 视觉层，不进入 ECS 实体；没有挂脚本的旧预制体也自动兼容。
        var nameplate = visual.Instance.GetComponentInChildren<PlayerNameplateView>(true) ??
                        visual.Instance.AddComponent<PlayerNameplateView>();
        visual.Nameplate = nameplate;
        UpdateNameplate(world.EntityManager, player, visual.Nameplate);

        // 坐标始终以 ECS PlayerCore 为准；Animator 仍可播默认/后续状态动画，但不能推动外观根节点。
        foreach (var animator in visual.Instance.GetComponentsInChildren<Animator>())
        {
            animator.applyRootMotion = false;
        }

        // 每个普通角色外观都用同一套 Idle/Run 控制器逻辑，不让 Animator 参与 ECS 实体移动。
        if (visual.Instance.GetComponent<PlayerVisualAnimationController>() == null)
        {
            visual.Instance.AddComponent<PlayerVisualAnimationController>();
        }

        var authoring = visual.Instance.GetComponent<CharacterVisualAuthoring>();
        if (authoring != null)
        {
            visual.PositionOffset = authoring.PositionOffset;
            visual.RotationOffset = quaternion.EulerXYZ(math.radians(authoring.RotationOffset));
            visual.Scale = authoring.UniformScale;
        }

        visual.BaseScale = visual.Instance.transform.localScale;
        ApplyTransform(
            visual,
            world.EntityManager.GetComponentData<LocalTransform>(player),
            0f,
            true);
        visual.HasFollowTransform = true;
    }

    /// <summary>
    /// 将 PlayerCore 的目标 Transform 平滑跟随到普通模型。
    /// 第一次生成或复活时直接定位，正常移动时使用指数插值减少网络快照带来的顿挫。
    /// </summary>
    private static void ApplyTransform(
        VisualState visual,
        LocalTransform playerTransform,
        float deltaTime,
        bool snap)
    {
        var worldPosition = playerTransform.Position + math.rotate(playerTransform.Rotation, visual.PositionOffset);
        var worldRotation = math.mul(playerTransform.Rotation, visual.RotationOffset);
        var targetPosition = new Vector3(worldPosition.x, worldPosition.y, worldPosition.z);
        var targetRotation = new Quaternion(
            worldRotation.value.x,
            worldRotation.value.y,
            worldRotation.value.z,
            worldRotation.value.w);

        if (snap)
        {
            visual.Instance.transform.SetPositionAndRotation(targetPosition, targetRotation);
        }
        else
        {
            // 指数插值不会因为帧率变化而改变跟随手感；数值越大，跟随越紧。
            const float positionFollowSharpness = 18f;
            const float rotationFollowSharpness = 18f;
            var positionFactor = 1f - Mathf.Exp(-positionFollowSharpness * Mathf.Max(0f, deltaTime));
            var rotationFactor = 1f - Mathf.Exp(-rotationFollowSharpness * Mathf.Max(0f, deltaTime));
            visual.Instance.transform.position = Vector3.Lerp(
                visual.Instance.transform.position,
                targetPosition,
                positionFactor);
            visual.Instance.transform.rotation = Quaternion.Slerp(
                visual.Instance.transform.rotation,
                targetRotation,
                rotationFactor);
        }

        visual.Instance.transform.localScale = visual.BaseScale * (visual.Scale * playerTransform.Scale);
    }

    /// <summary>
    /// 从网络身份和房间成员快照解析名字。
    /// 本地玩家的 NetworkRoomPlayer 可能比视觉对象晚一帧绑定，因此允许使用
    /// FantasyNetworkManager 的当前身份作为回退；单机玩家仍然不会显示名字牌。
    /// </summary>
    private static void UpdateNameplate(EntityManager entityManager, Entity player, PlayerNameplateView nameplate)
    {
        // 兼容名字牌组件挂在角色根节点或 NameAnchor 子节点的两种预制体结构。
        if (nameplate == null)
        {
            return;
        }

        var roomPlayerId = 0L;
        var hasNetworkIdentity = false;
        if (entityManager.HasComponent<NetworkRoomPlayer>(player))
        {
            var identity = entityManager.GetComponentData<NetworkRoomPlayer>(player);
            if (identity.IsValid)
            {
                roomPlayerId = identity.RoomPlayerId;
                hasNetworkIdentity = roomPlayerId != 0;
            }
        }

        // 身份绑定系统尚未处理本地实体时，直接使用网络管理器的当前 RoomPlayerId。
        if (!hasNetworkIdentity && entityManager.HasComponent<LocalPlayerTag>(player))
        {
            var network = FantasyNetworkManager.Instance;
            if (network != null && network.RoomId != 0 && network.RoomPlayerId != 0)
            {
                roomPlayerId = network.RoomPlayerId;
                hasNetworkIdentity = true;
            }
        }

        if (!hasNetworkIdentity || !TryFindUsername(entityManager, roomPlayerId, out var username))
        {
            nameplate.SetUsername(string.Empty, false);
            return;
        }

        nameplate.SetUsername(username, true);
    }

    private static bool TryFindUsername(EntityManager entityManager, long roomPlayerId, out string username)
    {
        username = string.Empty;
        if (SystemAPIShim.TryGetMembersEntity(entityManager, out var membersEntity) &&
            entityManager.HasBuffer<NetworkRoomMember>(membersEntity))
        {
            var members = entityManager.GetBuffer<NetworkRoomMember>(membersEntity);
            for (var index = 0; index < members.Length; index++)
            {
                var member = members[index];
                if (member.RoomPlayerId == roomPlayerId && !member.UserName.IsEmpty)
                {
                    username = member.UserName.ToString();
                    return true;
                }
            }
        }

        // ECS Bridge 还未复制本帧快照时，从网络管理器的纯 C# 快照回退一次。
        var network = FantasyNetworkManager.Instance;
        if (network == null)
        {
            return false;
        }

        if (network.RoomPlayerId == roomPlayerId && !string.IsNullOrWhiteSpace(network.UserName))
        {
            username = network.UserName;
            return true;
        }

        foreach (var member in network.RoomMembers)
        {
            if (member.RoomPlayerId == roomPlayerId && !string.IsNullOrWhiteSpace(member.UserName))
            {
                username = member.UserName;
                return true;
            }
        }

        return false;
    }

    // MonoBehaviour cannot call SystemAPI directly, so use the standard ECS query API.
    private static class SystemAPIShim
    {
        public static bool TryGetMembersEntity(EntityManager entityManager, out Entity entity)
        {
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<NetworkRoomMembersState>());
            entity = query.IsEmptyIgnoreFilter ? Entity.Null : query.GetSingletonEntity();
            return entity != Entity.Null;
        }
    }

    /// <summary>实体销毁、换角色或切场景时同步销毁对应的普通模型。</summary>
    private void ReleaseVisual(Entity player)
    {
        if (!visuals.TryGetValue(player, out var visual))
        {
            return;
        }

        visuals.Remove(player);
        visual.LoadVersion++;
        if (visual.Instance != null)
        {
            Destroy(visual.Instance);
        }
    }

    private void OnDestroy()
    {
        foreach (var visual in visuals.Values)
        {
            if (visual.Instance != null)
            {
                Destroy(visual.Instance);
            }
        }

        visuals.Clear();
        if (instance == this)
        {
            instance = null;
        }
    }
}
