#if FANTASY_UNITY
using Fantasy;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;
using UnityEngine;

namespace FantasyNetFriends{


/// <summary>被好友直接拉入房间：保存服务器返回的身份并打开 RoomPanel。</summary>
public sealed class G2C_InvitedToRoomMessageHandler : Message<G2C_InvitedToRoomMessage>
{
    protected override async FTask Run(Session session, G2C_InvitedToRoomMessage message)
    {
        var network = FantasyNetworkManager.Instance;
        if (network != null && network.IsCurrentSession(session))
        {
            network.SetIdentity(message.RoomId, message.RoomPlayerId);
            network.SetRoomMetadata(message.RoomName, message.MaxPlayerCount);
            UIManager.Instance?.HidePanel(UiPanelId.Lobby);
            UIManager.Instance?.ShowPanel(UiPanelId.Room);
        }
        await FTask.CompletedTask;
    }
}
}

#endif
