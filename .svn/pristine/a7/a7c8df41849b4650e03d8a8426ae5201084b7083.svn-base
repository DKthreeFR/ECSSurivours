#if FANTASY_UNITY
using Fantasy;
using Unity.Entities;
using UnityEngine;

/// <summary>
/// 将本地 ECS 武器产生的开火意图发送给服务端。
/// 它不创建子弹，也不判定伤害，只负责 ECS 与 Fantasy Session 之间的适配。
/// </summary>
[DisallowMultipleComponent]
public sealed class NetworkWeaponFireSender : MonoBehaviour
{
    private World world;
    private EntityQuery localPlayerQuery;

    private void Update()
    {
        var network = FantasyNetworkManager.Instance;
        if (!TryGetLocalPlayer(out var localPlayer))
        {
            return;
        }

        // 与命中发送器一样，死亡快照和 MonoBehaviour Update 可能落在同一渲染帧。
        // 发送前再次检查死亡标记，防止死亡前已排队的开火意图继续出网。
        if (world.EntityManager.HasComponent<CharacterDead>(localPlayer) &&
            world.EntityManager.IsComponentEnabled<CharacterDead>(localPlayer))
        {
            if (world.EntityManager.HasBuffer<NetworkWeaponFireIntent>(localPlayer))
            {
                world.EntityManager.GetBuffer<NetworkWeaponFireIntent>(localPlayer).Clear();
            }

            return;
        }

        var buffer = world.EntityManager.GetBuffer<NetworkWeaponFireIntent>(localPlayer);
        if (buffer.Length == 0)
        {
            return;
        }

        if (!CanSend(network))
        {
            buffer.Clear();
            return;
        }

        for (var index = 0; index < buffer.Length; index++)
        {
            var fire = buffer[index];
            if (fire.WeaponId.IsEmpty)
            {
                continue;
            }

            network.Session.C2G_WeaponFireMessage(
                fire.WeaponId.ToString(),
                fire.Direction.x,
                fire.Direction.y);
        }

        buffer.Clear();
    }

    private bool TryGetLocalPlayer(out Entity player)
    {
        player = Entity.Null;
        var currentWorld = World.DefaultGameObjectInjectionWorld;
        if (currentWorld == null || !currentWorld.IsCreated)
        {
            return false;
        }

        if (world != currentWorld)
        {
            world = currentWorld;
            localPlayerQuery = world.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<LocalPlayerTag>(),
                ComponentType.ReadOnly<NetworkWeaponFireIntent>());
        }

        if (localPlayerQuery.CalculateEntityCount() != 1)
        {
            return false;
        }

        player = localPlayerQuery.GetSingletonEntity();
        return true;
    }

    private static bool CanSend(FantasyNetworkManager network)
    {
        return network != null &&
               network.IsConnected &&
               network.Session != null &&
               !network.Session.IsDisposed &&
               network.RoomId != 0 &&
               network.RoomPlayerId != 0 &&
               network.RoomState == 2;
    }
}
#endif
