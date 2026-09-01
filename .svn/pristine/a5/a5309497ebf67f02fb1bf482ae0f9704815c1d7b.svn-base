using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>处理客户端提交的属性卡选择请求。</summary>
public sealed class C2G_SelectUpgradeCardRequestHandler
    : MessageRPC<C2G_SelectUpgradeCardRequest, G2C_SelectUpgradeCardResponse>
{
    /// <summary>校验 CardId、应用服务端属性，并返回当前成员的权威运行数值。</summary>
    protected override async FTask Run(Session session, C2G_SelectUpgradeCardRequest request,
        G2C_SelectUpgradeCardResponse response, Action reply)
    {
        var manager = session.Scene.GetComponent<RoomManagerComponent>();
        uint errorCode = 0;
        if (manager == null || !UpgradeSettlementHelper.TrySelect(manager, session, request.CardId,
                out var room, out var player, out var card, out errorCode))
        {
            response.ErrorCode = errorCode == 0 ? RoomErrorCode.NotInRoom : errorCode;
            Log.Warning($"[Upgrade] Select rejected: SessionId={session.Id}, CardId={request.CardId}, ErrorCode={response.ErrorCode}");
            reply();
            await FTask.CompletedTask;
            return;
        }

        response.CardId = card.CardId;
        response.MaxHp = player.MaxHp;
        response.CurrentHp = player.CurrentHp;
        response.MoveSpeed = player.MoveSpeed;
        response.PickupRange = player.PickupRange;
        response.PickupSpeed = player.PickupSpeed;
        reply();
        Log.Info($"[Upgrade] Selected: RoomId={room.Id}, RoomPlayerId={player.Id}, CardId={card.CardId}");
        await FTask.CompletedTask;
    }
}
