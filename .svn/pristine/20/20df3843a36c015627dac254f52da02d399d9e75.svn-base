#if FANTASY_UNITY
using Fantasy;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace FantasyNetFriends{


/// <summary>聊天推送进入网络层队列，由 ChatPanel 在主线程生成气泡。</summary>
public sealed class G2C_ChatMessageHandler : Message<G2C_ChatMessage>
{
    protected override async FTask Run(Session session, G2C_ChatMessage message)
    {
        var network = FantasyNetworkManager.Instance;
        if (network != null && network.IsCurrentSession(session))
        {
            UnityEngine.Debug.Log(
                $"[ChatNetwork] 收到聊天消息: From={message.FromAccountId}, To={message.ToAccountId}, Length={message.Content?.Length ?? 0}");
            network.AddChat(message);
        }
        await FTask.CompletedTask;
    }
}

}

#endif
