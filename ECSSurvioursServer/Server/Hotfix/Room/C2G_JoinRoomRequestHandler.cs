using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>
/// 加入房间 RPC 的服务端业务入口。
/// 客户端只提交目标 RoomId；当前连接对应的 RoomPlayerId 由服务端创建 RoomPlayer 后决定。
/// </summary>
public sealed class C2G_JoinRoomRequestHandler : MessageRPC<C2G_JoinRoomRequest, G2C_JoinRoomResponse>
{
    /// <summary>
    /// 在 Gate Scene 收到加入房间请求时执行。
    /// 通过房间注册表完成存在性、重复入房和人数上限检查，再把服务端确认的成员身份写入响应。
    /// </summary>
    /// <param name="session">Fantasy 为当前网络连接维护的服务端 Session。</param>
    /// <param name="request">客户端发送的目标房间 ID。</param>
    /// <param name="response">将由 MessageRPC 基类自动发送回客户端的响应对象。</param>
    /// <param name="reply">可用于提前回复；本处理器没有额外异步阶段，因此交由基类在方法结束后统一回复。</param>
    /// <returns>表示本次 RPC 处理完成的 Fantasy 异步任务。</returns>
    protected override async FTask Run(Session session, C2G_JoinRoomRequest request, G2C_JoinRoomResponse response, Action reply)
    {
        var roomManager = session.Scene.GetComponent<RoomManagerComponent>();

        if (roomManager == null)
        {
            response.ErrorCode = RoomErrorCode.RoomNotFound;
            await FTask.CompletedTask;
            return;
        }

        if (!roomManager.TryJoinRoom(session, request.RoomId, out var room, out var player, out var errorCode))
        {
            response.ErrorCode = errorCode;
            await FTask.CompletedTask;
            return;
        }

        response.RoomId = room.Id;
        response.RoomPlayerId = player.Id;
        response.RoomName = room.Name;
        response.MaxPlayerCount = room.MaxPlayerCount;
        response.CurrentPlayerCount = room.Members.Count;

        // 先确认当前连接对应的 RoomPlayerId，再广播包含成员列表的房间状态。
        // 这样客户端的房间广播校验不会因为 RPC 响应尚未到达而丢弃合法状态。
        reply();
        RoomStateBroadcastHelper.Broadcast(room);
        Log.Info($"[Room] Joined: RoomId={room.Id}, RoomPlayerId={player.Id}, CurrentPlayers={room.Members.Count}/{room.MaxPlayerCount}");
        await FTask.CompletedTask;
    }
}
