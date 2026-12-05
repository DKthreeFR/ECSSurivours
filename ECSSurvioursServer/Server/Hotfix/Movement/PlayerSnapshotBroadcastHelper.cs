using Fantasy.Network;

namespace Fantasy;

/// <summary>
/// 将 Movement 模块计算出的服务端权威位置广播给房间成员。
/// </summary>
public static class PlayerSnapshotBroadcastHelper
{
    /// <summary>
    /// 为每个正在游戏的房间发送一次完整位置快照。
    /// </summary>
    /// <param name="roomManager">当前 Gate Scene 的房间注册表。</param>
    /// <param name="serverTick">刚刚完成的服务端移动 Tick。</param>
    public static void BroadcastPlayingRooms(RoomManagerComponent roomManager, long serverTick)
    {
        var playingRoomCount = 0;

        foreach (var room in roomManager.Rooms.Values)
        {
            // 大厅中的房间没有需要同步的游戏位置。
            if (room.State != Room.PlayingState || room.WaveState != Room.WavePlayingState)
            {
                continue;
            }

            playingRoomCount++;
            BroadcastRoom(room, serverTick);
        }

        // 一秒输出一次广播入口诊断，确认服务端已经找到 Playing 房间。
        if (serverTick % MovementConstants.TickRate == 0)
        {
            Log.Info($"[Movement] Snapshot broadcast: ServerTick={serverTick}, PlayingRooms={playingRoomCount}");
        }
    }

    /// <summary>
    /// 把一个房间当前所有成员的位置放入快照，并发送给该房间的每个有效连接。
    /// </summary>
    /// <param name="room">要广播的服务端权威房间。</param>
    /// <param name="serverTick">生成这份快照时的服务端 Tick。</param>
    private static void BroadcastRoom(Room room, long serverTick)
    {
        foreach (var member in room.Members.Values)
        {
            var memberSession = member.Session.Value;

            if (memberSession == null || memberSession.IsDisposed)
            {
                continue;
            }

            // 每个 Session 使用独立消息对象，不能把同一个对象发送给多个客户端。
            // Fantasy 消息使用对象池；一个消息被发送并回收后，其他客户端不能继续使用它。
            var message = G2C_PlayerSnapshotMessage.Create();
            message.RoomId = room.Id;
            message.ServerTick = serverTick;

            foreach (var roomPlayer in room.Members.Values)
            {
                var positionState = PlayerPositionState.Create();
                positionState.RoomPlayerId = roomPlayer.Id;
                positionState.PositionX = roomPlayer.PositionX;
                positionState.PositionY = roomPlayer.PositionY;
                positionState.PositionZ = roomPlayer.PositionZ;
                positionState.LastProcessedInputTick = roomPlayer.LastProcessedInputTick;
                positionState.MaxHp = roomPlayer.MaxHp;
                positionState.CurrentHp = roomPlayer.CurrentHp;
                positionState.IsDead = roomPlayer.IsDead;
                positionState.RespawnTicksRemaining = roomPlayer.RespawnTicksRemaining;
                positionState.Gold = roomPlayer.Gold;
                positionState.Experience = roomPlayer.Experience;
                positionState.PendingUpgradeSelections = roomPlayer.PendingUpgradeSelections;
                positionState.Level = roomPlayer.Level;
                positionState.NextLevelExperience = roomPlayer.NextLevelExperience;
                positionState.PickupRange = roomPlayer.PickupRange;
                positionState.PickupSpeed = roomPlayer.PickupSpeed;
                positionState.MoveSpeed = roomPlayer.MoveSpeed;
                //message的PLayers式一个List<PlayerPostionState>
                message.Players.Add(positionState);
            }

            try
            {
                memberSession.Send(message);
            }
            finally
            {
                // 与房间状态广播保持同一生命周期处理方式：发送完成后释放根消息，
                // 根消息会继续释放 Players 中的子消息并归还对象池。
                message.Dispose();
            }
        }
    }
}
