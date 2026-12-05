#if FANTASY_UNITY
using Fantasy;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

/// <summary>只复制当前连接、本房间、属于自己的权威伤害结果，不保留对象池消息。</summary>
public sealed class G2C_WeaponHitResultMessageHandler : Message<G2C_WeaponHitResultMessage>
{
    protected override async FTask Run(Session session, G2C_WeaponHitResultMessage message)
    {
        var network = FantasyNetworkManager.Instance;
        if (network != null && network.IsCurrentSession(session))
            network.AddDamageResults(message);
        await FTask.CompletedTask;
    }
}
#endif
