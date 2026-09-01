using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>
/// 处理结算面板的重新开始确认。
/// 每次点击只代表当前 Session 的确认，真正重置房间必须由服务端确认全员都已点击。
/// </summary>
public sealed class C2G_RestartRoomMessageHandler : Message<C2G_RestartRoomMessage>
{
    /// <summary>记录当前成员确认，并在全员确认后重置 Wave 和玩家状态。</summary>
    protected override async FTask Run(Session session, C2G_RestartRoomMessage message)
    {
        var roomManager = session.Scene.GetComponent<RoomManagerComponent>();
        if (roomManager == null ||
            !roomManager.TryRestartRoom(session, out var room, out var player, out var restarted))
        {
            Log.Warning($"[Room] Restart rejected: SessionId={session.Id}, reason=Invalid room state");
            await FTask.CompletedTask;
            return;
        }

        RoomStateBroadcastHelper.Broadcast(room);
        if (restarted)
        {
            // 立即发送新的进行中 Wave 状态，不必等下一次固定 Tick 才让客户端关闭结算面板。
            var simulation = roomManager.Scene.GetComponent<EnemySimulationState>();
            WaveStateBroadcastHelper.Broadcast(room, simulation?.ServerTick ?? 0);
        }
        Log.Info($"[Room] Restart ready: RoomId={room.Id}, RoomPlayerId={player.Id}, " +
                 $"Restarted={restarted}");
        await FTask.CompletedTask;
    }
}
