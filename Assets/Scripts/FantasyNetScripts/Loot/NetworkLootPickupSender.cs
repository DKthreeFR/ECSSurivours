#if FANTASY_UNITY
using System.Collections.Generic;
using Fantasy;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

/// <summary>检测本地玩家附近的网络掉落，并发送一次拾取意图。</summary>
[UnityEngine.DisallowMultipleComponent]
public sealed class NetworkLootPickupSender : UnityEngine.MonoBehaviour
{
    private World world;
    private EntityQuery playerQuery;
    private EntityQuery lootQuery;
    private readonly List<Entity> pending = new();

    /// <summary>在主线程读取 ECS 位置并向服务端提交拾取请求。</summary>
    private void Update()
    {
        var network = FantasyNetworkManager.Instance;
        if (!CanSend(network) || !EnsureQueries() || playerQuery.CalculateEntityCount() != 1)
        {
            return;
        }

        var em = world.EntityManager;
        var player = playerQuery.GetSingletonEntity();
        var playerPosition = em.GetComponentData<LocalTransform>(player).Position;
        var range = 0.6f;
        if (em.HasComponent<PlayerExpPickInfo>(player))
        {
            range = math.max(0.1f, em.GetComponentData<PlayerExpPickInfo>(player).PickupRadius);
        }

        pending.Clear();
        using var entities = lootQuery.ToEntityArray(Unity.Collections.Allocator.Temp);
        foreach (var entity in entities)
        {
            if (!em.Exists(entity)) continue;
            if (em.HasComponent<NetworkLootPickupCooldown>(entity) &&
                em.GetComponentData<NetworkLootPickupCooldown>(entity).NextAttemptTime >
                UnityEngine.Time.unscaledTimeAsDouble)
            {
                continue;
            }
            var position = em.GetComponentData<LocalTransform>(entity).Position;
            // 与服务端一样只比较水平距离；模型中心的 Y 偏移不应阻止拾取。
            var offset = new float2(position.x - playerPosition.x, position.z - playerPosition.z);
            if (math.lengthsq(offset) <= range * range) pending.Add(entity);
        }

        foreach (var entity in pending)
        {
            var dropId = em.GetComponentData<NetworkLootVisual>(entity).DropId;
            network.Session.C2G_PickupLootMessage(dropId);
            var cooldown = new NetworkLootPickupCooldown
            {
                NextAttemptTime = UnityEngine.Time.unscaledTimeAsDouble + 0.25d
            };
            if (em.HasComponent<NetworkLootPickupCooldown>(entity))
            {
                em.SetComponentData(entity, cooldown);
            }
            else
            {
                em.AddComponent<NetworkLootPickupCooldown>(entity);
                em.SetComponentData(entity, cooldown);
            }
        }
    }

    /// <summary>缓存当前 ECS World 中的本地玩家和网络掉落查询。</summary>
    private bool EnsureQueries()
    {
        var current = World.DefaultGameObjectInjectionWorld;
        if (current == null || !current.IsCreated) return false;
        if (world == current) return true;
        world = current;
        playerQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<LocalPlayerTag>(),
            ComponentType.ReadOnly<LocalTransform>());
        lootQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<NetworkLootTag>(),
            ComponentType.ReadOnly<NetworkLootVisual>(), ComponentType.ReadOnly<LocalTransform>());
        return true;
    }

    /// <summary>确认当前处于已连接且正在游戏的联机房间。</summary>
    private static bool CanSend(FantasyNetworkManager network) => network != null && network.IsConnected &&
        !network.IsSettlementInputLocked &&
        network.Session != null && !network.Session.IsDisposed && network.RoomId != 0 &&
        network.RoomPlayerId != 0 && network.RoomState == 2;
}
#endif
