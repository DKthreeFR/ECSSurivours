using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>处理客户端刷新属性卡的请求。</summary>
public sealed class C2G_RefreshUpgradeRequestHandler
    : MessageRPC<C2G_RefreshUpgradeRequest, G2C_RefreshUpgradeResponse>
{
    /// <summary>由服务端校验金币、重抽属性卡并返回刷新结果。</summary>
    protected override async FTask Run(Session session, C2G_RefreshUpgradeRequest request,
        G2C_RefreshUpgradeResponse response, Action reply)
    {
        var manager = session.Scene.GetComponent<RoomManagerComponent>();
        uint errorCode = 0;
        if (manager == null || !UpgradeSettlementHelper.TryRefresh(manager, session,
                out var room, out var player, out var options, out errorCode))
        {
            response.ErrorCode = errorCode == 0 ? RoomErrorCode.NotInRoom : errorCode;
            Log.Warning($"[Upgrade] Refresh rejected: SessionId={session.Id}, ErrorCode={response.ErrorCode}");
            reply();
            await FTask.CompletedTask;
            return;
        }

        response.Gold = player.Gold;
        response.RefreshCost = player.UpgradeRefreshCost;
        response.RefreshCount = player.UpgradeRefreshCount;
        foreach (var option in options)
        {
            var state = UpgradeCardState.Create();
            state.CardId = option.CardId;
            state.EffectType = UpgradeCardCatalog.AttributeEffectType;
            state.AttributeType = option.AttributeType;
            state.AttributeValue = option.AttributeValue;
            response.Options.Add(state);
        }

        reply();
        await FTask.CompletedTask;
    }
}
