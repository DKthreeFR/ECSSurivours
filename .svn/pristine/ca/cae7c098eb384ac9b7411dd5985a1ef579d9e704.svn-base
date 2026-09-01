#if FANTASY_UNITY
using System.Collections.Generic;
using Fantasy;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;
using UnityEngine;

/// <summary>接收服务端属性结算状态，并保存为客户端托管纯值快照。</summary>
public sealed class G2C_UpgradeStateMessageHandler : Message<G2C_UpgradeStateMessage>
{
    /// <summary>校验当前连接和房间后，把对象池消息复制给网络管理器。</summary>
    protected override async FTask Run(Session session, G2C_UpgradeStateMessage message)
    {
        var network = FantasyNetworkManager.Instance;
        if (network == null || !network.IsCurrentSession(session) ||
            network.RoomId == 0 || network.RoomId != message.RoomId)
        {
            await FTask.CompletedTask;
            return;
        }

        network.SetUpgradeState(message);
        if (message.IsOpen)
        {
            UIManager.Instance?.ShowPanel(UiPanelId.UpgradeSelection);
        }
        else
        {
            UIManager.Instance?.HidePanel(UiPanelId.UpgradeSelection);
        }
        await FTask.CompletedTask;
    }
}
#endif
