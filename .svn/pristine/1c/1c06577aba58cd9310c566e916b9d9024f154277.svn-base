using Fantasy.Network;

namespace Fantasy;

/// <summary>
/// 将服务端确认的开火事件广播给当前房间。
/// 事件只描述视觉所需的出生点和方向，不把子弹实体交给客户端。
/// </summary>
public static class WeaponFireBroadcastHelper
{
    public static void Broadcast(
        Room room,
        RoomPlayer player,
        string weaponId,
        float directionX,
        float directionZ)
    {
        foreach (var member in room.Members.Values)
        {
            var session = member.Session.Value;
            if (session == null || session.IsDisposed)
            {
                continue;
            }

            var message = G2C_WeaponFireMessage.Create();
            message.RoomId = room.Id;
            message.RoomPlayerId = player.Id;
            message.WeaponId = weaponId;
            message.PositionX = player.PositionX;
            message.PositionY = player.PositionY;
            message.PositionZ = player.PositionZ;
            message.DirectionX = directionX;
            message.DirectionZ = directionZ;

            try
            {
                session.Send(message);
            }
            finally
            {
                message.Dispose();
            }
        }
    }
}
