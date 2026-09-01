using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>更新角色选择阶段的成员准备状态。</summary>
public sealed class C2G_SetLoadoutReadyMessageHandler : Message<C2G_SetLoadoutReadyMessage>
{
    protected override async FTask Run(Session session, C2G_SetLoadoutReadyMessage message)
    {
        var manager = session.Scene.GetComponent<RoomManagerComponent>();
        uint errorCode = 0;
        if (manager == null || !manager.TrySetLoadoutReady(session, message.IsReady,
                out var room, out var player, out errorCode))
        {
            Log.Warning($"[Loadout] Ready rejected: SessionId={session.Id}, IsReady={message.IsReady}, ErrorCode={errorCode}");
            return;
        }

        RoomStateBroadcastHelper.Broadcast(room);
        Log.Info($"[Loadout] Ready updated: RoomId={room.Id}, RoomPlayerId={player.Id}, IsReady={player.IsLoadoutReady}");
        await FTask.CompletedTask;
    }
}
