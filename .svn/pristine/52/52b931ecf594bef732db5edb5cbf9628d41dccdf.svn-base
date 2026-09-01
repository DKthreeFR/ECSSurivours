using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>
/// 准备状态单向消息的服务端入口。
/// 客户端只发送 true/false，服务端通过当前 Session 决定应该修改哪个 RoomPlayer。
/// </summary>
public sealed class C2G_ReadyMessageHandler : Message<C2G_ReadyMessage>
{
    /// <summary>
    /// 收到准备或取消准备消息时更新服务端内存中的 RoomPlayer 状态。
    /// 由于协议是 IMessage，服务端没有单独的 RPC 响应；验证结果通过服务端日志观察，后续再改为房间状态广播。
    /// </summary>
    /// <param name="session">Fantasy 为当前网络连接维护的 Session。</param>
    /// <param name="message">客户端请求设置的准备状态。</param>
    /// <returns>表示消息处理完成的 Fantasy 异步任务。</returns>
    ///
    /// 客户端发送消息是会自动将自己的Session发过来的
    protected override async FTask Run(Session session, C2G_ReadyMessage message)
    {
        var roomManager = session.Scene.GetComponent<RoomManagerComponent>();

        if (roomManager == null ||
            !roomManager.TrySetReady(session, message.IsReady, out var room, out var player))
        {
            Log.Warning($"[Room] Ready ignored: SessionId={session.Id}, IsReady={message.IsReady}, reason=Session is not in a valid room");
            await FTask.CompletedTask;
            return;
        }

        RoomStateBroadcastHelper.Broadcast(room);
        Log.Info($"[Room] Ready updated: RoomId={room.Id}, RoomPlayerId={player.Id}, IsReady={player.IsReady}, ReadyPlayers={CountReadyPlayers(room)}");
        await FTask.CompletedTask;
    }

    /// <summary>
    /// 统计当前房间已经准备的成员数量，用于服务端验证日志。
    /// </summary>
    /// <param name="room">要统计的房间。</param>
    /// <returns>当前 IsReady 为 true 的成员数。</returns>
    private static int CountReadyPlayers(Room room)
    {
        var readyCount = 0;

        foreach (var player in room.Members.Values)
        {
            if (player.IsReady)
            {
                readyCount++;
            }
        }

        return readyCount;
    }
}
