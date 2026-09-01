#if FANTASY_UNITY
using Fantasy;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

/// <summary>
/// 接收服务端确认的武器开火事件。
/// 处理器只复制纯值，不直接创建 ECS 实体；实体创建由网络 Combat ECS 系统在主线程完成。
/// </summary>
public sealed class G2C_WeaponFireMessageHandler : Message<G2C_WeaponFireMessage>
{
    protected override async FTask Run(Session session, G2C_WeaponFireMessage message)
    {
        var network = FantasyNetworkManager.Instance;
        if (network == null ||
            !network.IsCurrentSession(session) ||
            network.RoomId != message.RoomId)
        {
            await FTask.CompletedTask;
            return;
        }

        // 发起者自己的本地子弹已经由 StraightBulletWeaponSystem 创建，
        // 不再用广播事件重复生成一枚；其他客户端才会把它作为远端视觉子弹。
        if (message.RoomPlayerId == network.RoomPlayerId)
        {
            await FTask.CompletedTask;
            return;
        }

        network.AddWeaponFire(message);
        await FTask.CompletedTask;
    }
}
#endif
