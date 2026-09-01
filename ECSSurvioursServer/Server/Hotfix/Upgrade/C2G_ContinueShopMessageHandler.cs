using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>处理成员点击商店继续。</summary>
public sealed class C2G_ContinueShopMessageHandler : Message<C2G_ContinueShopMessage>
{
    /// <summary>只记录当前成员的确认，所有成员确认后才恢复 Wave 推进。</summary>
    protected override async FTask Run(Session session, C2G_ContinueShopMessage message)
    {
        var manager = session.Scene.GetComponent<RoomManagerComponent>();
        if (manager == null || !ShopSettlementHelper.TryContinue(manager, session,
                out var room, out var player))
        {
            Log.Warning($"[Shop] Continue rejected: SessionId={session.Id}");
            await FTask.CompletedTask;
            return;
        }

        Log.Info($"[Shop] Continue: RoomId={room.Id}, RoomPlayerId={player.Id}, " +
                 $"Ready={ShopStateBroadcastHelper.CountReadyPlayers(room)}/{room.Members.Count}");
        await FTask.CompletedTask;
    }
}
