using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>
/// 处理客户端的一次武器开火意图。
/// 服务端只接受当前 Session 已确认的直线武器，并使用服务端玩家位置生成广播事件。
/// </summary>
public sealed class C2G_WeaponFireMessageHandler : Message<C2G_WeaponFireMessage>
{
    protected override async FTask Run(Session session, C2G_WeaponFireMessage message)
    {
        var roomManager = session.Scene.GetComponent<RoomManagerComponent>();
        if (roomManager == null ||
            !roomManager.TryGetRoomPlayer(session, out var room, out var player))
        {
            await FTask.CompletedTask;
            return;
        }

        if (room.State != Room.PlayingState ||
            message.WeaponId != LoadoutCatalog.StraightWeaponId ||
            !player.Weapons.Exists(weapon => weapon.WeaponId == message.WeaponId))
        {
            await FTask.CompletedTask;
            return;
        }

        var simulation = session.Scene.GetComponent<MovementSimulationState>();
        var serverTick = simulation?.ServerTick ?? 0;
        if (player.LastWeaponFireServerTick == serverTick)
        {
            // 每个固定 Tick 最多接受一次直线开火事件，避免恶意刷包让其他客户端生成无限子弹。
            await FTask.CompletedTask;
            return;
        }

        var directionX = message.DirectionX;
        var directionZ = message.DirectionZ;
        var lengthSquared = directionX * directionX + directionZ * directionZ;
        if (!IsFinite(lengthSquared) || lengthSquared < 0.0001f)
        {
            await FTask.CompletedTask;
            return;
        }

        var inverseLength = 1f / MathF.Sqrt(lengthSquared);
        directionX *= inverseLength;
        directionZ *= inverseLength;

        player.LastWeaponFireServerTick = serverTick;
        WeaponFireBroadcastHelper.Broadcast(
            room,
            player,
            LoadoutCatalog.StraightWeaponId,
            directionX,
            directionZ);

        await FTask.CompletedTask;
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
