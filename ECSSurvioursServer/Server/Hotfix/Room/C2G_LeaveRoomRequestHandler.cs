using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>处理大厅内玩家主动离开房间的 RPC。</summary>
public sealed class C2G_LeaveRoomRequestHandler : MessageRPC<C2G_LeaveRoomRequest, G2C_LeaveRoomResponse>
{
    /// <summary>
    /// 服务端根据 Session 移除当前成员；随后把剩余成员的权威房间状态广播出去。
    /// </summary>
    protected override async FTask Run(Session session, C2G_LeaveRoomRequest request,
        G2C_LeaveRoomResponse response, Action reply)
    {
        var manager = session.Scene.GetComponent<RoomManagerComponent>();
        if (manager == null || !manager.TryRemoveRoomMember(session.Id, out var remainingRoom,
                out var roomId, out var roomPlayerId))
        {
            response.ErrorCode = RoomErrorCode.LeaveRoomFailed;
            await FTask.CompletedTask;
            return;
        }

        // 先回复离开者，客户端收到成功响应后才清掉自己的 RoomId 和 RoomPlayerId。
        reply();

        if (remainingRoom != null)
        {
            RoomStateBroadcastHelper.Broadcast(remainingRoom);
        }

        PlayerMovementSimulationRunner.StopIfNoPlayingRooms(manager);
        EnemySimulationRunner.StopIfNoPlayingRooms(manager);
        Log.Info($"[Room] Member left: RoomId={roomId}, RoomPlayerId={roomPlayerId}, " +
                 $"RemainingPlayers={remainingRoom?.Members.Count ?? 0}");
        await FTask.CompletedTask;
    }
}
