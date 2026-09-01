#if FANTASY_UNITY
using System.Collections.Generic;
using Fantasy;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;
using UnityEngine;

/// <summary>接收服务端商店状态并驱动现有商店面板。</summary>
public sealed class G2C_ShopStateMessageHandler : Message<G2C_ShopStateMessage>
{
    /// <summary>校验当前连接和房间后保存商店快照，并显示或隐藏商店面板。</summary>
    protected override async FTask Run(Session session, G2C_ShopStateMessage message)
    {
        var network = FantasyNetworkManager.Instance;
        if (network == null || !network.IsCurrentSession(session) ||
            network.RoomId == 0 || network.RoomId != message.RoomId)
        {
            await FTask.CompletedTask;
            return;
        }

        network.SetShopState(message);
        if (message.IsOpen)
        {
            UIManager.Instance?.ShowPanel(UiPanelId.Shop);
        }
        else
        {
            UIManager.Instance?.HidePanel(UiPanelId.Shop);
        }

        await FTask.CompletedTask;
    }
}
#endif
