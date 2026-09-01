using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>处理客户端刷新商店卡的请求。</summary>
public sealed class C2G_RefreshShopRequestHandler
    : MessageRPC<C2G_RefreshShopRequest, G2C_RefreshShopResponse>
{
    /// <summary>由服务端校验金币、重抽商店卡并返回刷新结果。</summary>
    protected override async FTask Run(Session session, C2G_RefreshShopRequest request,
        G2C_RefreshShopResponse response, Action reply)
    {
        var manager = session.Scene.GetComponent<RoomManagerComponent>();
        uint errorCode = 0;
        if (manager == null || !ShopSettlementHelper.TryRefresh(manager, session,
                out var room, out var player, out var options, out errorCode))
        {
            response.ErrorCode = errorCode == 0 ? RoomErrorCode.NotInRoom : errorCode;
            Log.Warning($"[Shop] Refresh rejected: SessionId={session.Id}, ErrorCode={response.ErrorCode}");
            reply();
            await FTask.CompletedTask;
            return;
        }

        response.Gold = player.Gold;
        response.RefreshCost = player.ShopRefreshCost;
        response.RefreshCount = player.ShopRefreshCount;
        foreach (var option in options)
        {
            var state = ShopCardState.Create();
            state.CardId = option.CardId;
            state.EffectType = option.EffectType;
            state.Price = option.Price;
            state.WeaponId = option.EffectType == ShopCardCatalog.WeaponEffectType
                ? option.CardId
                : string.Empty;
            state.IsLocked = player.LockedShopCardIds.Contains(option.CardId);
            response.Options.Add(state);
        }

        reply();
        await FTask.CompletedTask;
    }
}
