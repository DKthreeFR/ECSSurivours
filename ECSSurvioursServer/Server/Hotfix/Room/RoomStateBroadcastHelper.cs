using Fantasy.Network;

namespace Fantasy;

/// <summary>
/// 将服务端房间实体转换成客户端可以公开查看的房间状态消息，并发送给房间成员。
/// </summary>
public static class RoomStateBroadcastHelper
{
    /// <summary>
    /// 把当前房间的权威状态广播给所有仍然有效的成员连接。
    /// 每个 Session 都使用独立的消息实例，因为 Fantasy 在发送后会自动回收对象池消息。
    /// </summary>
    /// <param name="room">要广播的服务端权威房间。</param>
    public static void Broadcast(Room room)
    {
        foreach (var member in room.Members.Values)
        {
            var memberSession = member.Session.Value;

            if (memberSession == null || memberSession.IsDisposed)
            {
                continue;
            }

            var message = G2C_RoomStateMessage.Create();
            message.RoomId = room.Id;
            message.RoomName = room.Name;
            message.MaxPlayerCount = room.MaxPlayerCount;
            message.RoomState = room.State;

            foreach (var roomMember in room.Members.Values)
            {
                var playerState = RoomPlayerState.Create();
                playerState.RoomPlayerId = roomMember.Id;
                playerState.IsReady = roomMember.IsReady;
                playerState.IsOwner = roomMember.Id == room.OwnerRoomPlayerId;
                playerState.CharacterId = roomMember.CharacterId;
                playerState.WeaponId = roomMember.WeaponId;
                playerState.IsLoadoutReady = roomMember.IsLoadoutReady;
                playerState.IsRestartReady = roomMember.IsRestartReady;
                playerState.UserName = roomMember.UserName ?? string.Empty;
                foreach (var weapon in roomMember.Weapons)
                {
                    var weaponState = WeaponRuntimeState.Create();
                    weaponState.WeaponId = weapon.WeaponId;
                    weaponState.Level = weapon.Level;
                    weaponState.AttackDamage = weapon.AttackDamage;
                    weaponState.Cooldown = weapon.Cooldown;
                    weaponState.DetectionSize = weapon.DetectionSize;
                    weaponState.BulletMoveSpeed = weapon.BulletMoveSpeed;
                    weaponState.RotationSpeed = weapon.RotationSpeed;
                    weaponState.OrbitDistance = weapon.OrbitDistance;
                    weaponState.OrbitCount = weapon.OrbitCount;
                    weaponState.AttackRange = weapon.AttackRange;
                    playerState.Weapons.Add(weaponState);
                }
                message.Players.Add(playerState);
            }

            try
            {
                //给房间内客户端每个玩家广播房间状态信息和其他玩家的信息
                memberSession.Send(message);
            }
            finally
            {
                // Session.Send 通常已经完成并回收了消息；这里用于发送异常时释放消息。
                message.Dispose();
            }
        }
    }
}
