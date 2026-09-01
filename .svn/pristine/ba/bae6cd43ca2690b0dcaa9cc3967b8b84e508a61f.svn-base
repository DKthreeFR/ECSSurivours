using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>
/// 创建房间 RPC 的服务端业务入口。
/// 客户端只能表达“想创建什么房间”；房间、成员、房主和两个 ID 均由服务端生成和保存。
/// </summary>
public sealed class C2G_CreateRoomRequestHandler : MessageRPC<C2G_CreateRoomRequest, G2C_CreateRoomResponse>
{
    /// <summary>
    /// 在 Gate Scene 收到创建房间请求时执行。
    /// 先校验不可信的客户端参数，再从当前 Session 建立成员身份，最后只把服务端确认后的结果写入响应。
    /// </summary>
    /// <param name="session">Fantasy 为当前网络连接维护的服务端 Session。</param>
    /// <param name="request">客户端发送的创建意图，不可直接视为权威数据。</param>
    /// <param name="response">将由 MessageRPC 基类自动发送回客户端的响应对象。</param>
    /// <param name="reply">可用于提前回复；本处理器没有额外异步阶段，因此交由基类在方法结束后统一回复。</param>
    /// <returns>表示本次 RPC 处理完成的 Fantasy 异步任务。</returns>
    protected override async FTask Run(Session session, C2G_CreateRoomRequest request, G2C_CreateRoomResponse response, Action reply)
    {
        var roomName = request.RoomName?.Trim() ?? string.Empty;

        if (!IsRoomNameValid(roomName))
        {
            response.ErrorCode = RoomErrorCode.InvalidRoomName;
            await FTask.CompletedTask;
            return;
        }

        if (!RoomManagerComponent.IsValidPlayerCount(request.MaxPlayerCount))
        {
            response.ErrorCode = RoomErrorCode.UnsupportedMaxPlayerCount;
            await FTask.CompletedTask;
            return;
        }
        
        //给当前Scene加入RoomManagerCompoent 同时也是让他绑定Scene
        var roomManager = session.Scene.GetOrAddComponent<RoomManagerComponent>();
        
        //使用扩展方法创建房间
        if (!roomManager.TryCreateRoom(session, roomName, request.MaxPlayerCount, out var room))
        {
            response.ErrorCode = RoomErrorCode.AlreadyInRoom;
            await FTask.CompletedTask;
            return;
        }

        response.RoomId = room.Id;
        response.RoomPlayerId = room.OwnerRoomPlayerId;
        response.RoomName = room.Name;
        response.MaxPlayerCount = room.MaxPlayerCount;

        // 先把服务端生成的 RoomId/RoomPlayerId 回给客户端。
        // 客户端收到身份后才能安全接受随后到达的房间状态广播。
        reply();
        RoomStateBroadcastHelper.Broadcast(room);
        Log.Info($"[Room] Created: RoomId={room.Id}, OwnerRoomPlayerId={room.OwnerRoomPlayerId}, Name={room.Name}, MaxPlayers={room.MaxPlayerCount}");
        await FTask.CompletedTask;
    }

    /// <summary>
    /// 统一执行房间名称的最小服务端校验。
    /// 客户端 UI 也可以提前提示，但服务端必须重复校验，因为网络请求可被任何客户端直接构造。
    /// </summary>
    /// <param name="roomName">去除首尾空白后的待校验名称。</param>
    /// <returns>名称可安全作为 V1 大厅显示文本时返回 true。</returns>
    private static bool IsRoomNameValid(string roomName)
    {
        if (roomName.Length == 0 || roomName.Length > RoomManagerComponent.MaxRoomNameLength)
        {
            return false;
        }

        foreach (var character in roomName)
        {
            if (char.IsControl(character))
            {
                return false;
            }
        }

        return true;
    }
}
