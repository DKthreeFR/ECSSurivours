#if FANTASY_UNITY
using Fantasy;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

/// <summary>处理同一账号在新连接登录后，旧连接收到的顶号通知。</summary>
public sealed class G2C_AccountReplacedMessageHandler : Message<G2C_AccountReplacedMessage>
{
    protected override async FTask Run(Session session, G2C_AccountReplacedMessage message)
    {
        var network = FantasyNetworkManager.Instance;
        if (network != null && network.IsCurrentSession(session))
        {
            network.HandleAccountReplaced(message.Reason);
        }

        await FTask.CompletedTask;
    }
}
#endif
