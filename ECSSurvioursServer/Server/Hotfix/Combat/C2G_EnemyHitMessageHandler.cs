using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>网络层只定位攻击者；校验与伤害结算由战斗模块负责。</summary>
public sealed class C2G_EnemyHitMessageHandler : Message<C2G_EnemyHitMessage>
{
    protected override async FTask Run(Session session, C2G_EnemyHitMessage message)
    {
        var roomManager = session.Scene.GetComponent<RoomManagerComponent>();
        if (roomManager != null &&
            roomManager.TryGetRoomPlayer(session, out var room, out var player))
        {
            PlayerWeaponHitValidator.TryQueue(room, player, message);
        }

        await FTask.CompletedTask;
    }
}
