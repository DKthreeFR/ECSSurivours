using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>处理客户端切换商店卡锁定状态的请求。</summary>
public sealed class C2G_ToggleShopLockRequestHandler
    : MessageRPC<C2G_ToggleShopLockRequest, G2C_ToggleShopLockResponse>
{
    /// <summary>由服务端校验卡牌下标并返回切换后的权威状态。</summary>
    protected override async FTask Run(Session session, C2G_ToggleShopLockRequest request,
        G2C_ToggleShopLockResponse response, Action reply)
    {
        var manager = session.Scene.GetComponent<RoomManagerComponent>();
        uint errorCode = 0;
        if (manager == null || !ShopSettlementHelper.TryToggleLock(manager, session, request.Index,
                out var room, out _, out var isLocked, out errorCode))
        {
            response.ErrorCode = errorCode == 0 ? RoomErrorCode.NotInRoom : errorCode;
            reply();
            await FTask.CompletedTask;
            return;
        }

        response.Index = request.Index;
        response.IsLocked = isLocked;
        reply();
        Log.Info($"[Shop] Lock updated: RoomId={room.Id}, Index={request.Index}, IsLocked={isLocked}");
        await FTask.CompletedTask;
    }
}
