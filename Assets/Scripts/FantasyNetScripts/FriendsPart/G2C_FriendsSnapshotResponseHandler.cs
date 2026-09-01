#if FANTASY_UNITY
using Fantasy;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace FantasyNetFriends
{

/// <summary>
/// 接收服务端主动推送的好友快照。
/// 该消息是 IMessage，不需要客户端提前发起 RPC 才能接收。
/// </summary>
public sealed class G2C_FriendsSnapshotMessageHandler : Message<G2C_FriendsSnapshotMessage>
{
    protected override async FTask Run(Session session, G2C_FriendsSnapshotMessage message)
    {
        var network = FantasyNetworkManager.Instance;
        if (network != null && network.IsCurrentSession(session))
        {
            UnityEngine.Debug.Log($"[FriendsNetwork] 收到好友快照: Friends={message.Friends.Count}, Requests={message.Requests.Count}");
            network.SetFriends(message);
        }

        await FTask.CompletedTask;
    }
}
}
#endif
