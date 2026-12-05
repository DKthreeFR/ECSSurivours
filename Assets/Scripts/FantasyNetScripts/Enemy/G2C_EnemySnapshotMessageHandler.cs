#if FANTASY_UNITY
using Fantasy;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;
using UnityEngine;

/// <summary>
/// 接收服务端敌人权威快照，并交给 FantasyNetworkManager 保存。
/// 网络 Handler 只保存纯值快照，后续由 ECS 系统根据 EnemyType 创建或更新实体。
/// </summary>
public sealed class G2C_EnemySnapshotMessageHandler : Message<G2C_EnemySnapshotMessage>
{
    /// <summary>
    /// 校验房间身份后复制敌人快照。
    /// 网络 Handler 不直接创建 ECS 实体，避免在 Fantasy 网络回调中修改 ECS 结构。
    /// </summary>
    protected override async FTask Run(Session session, G2C_EnemySnapshotMessage message)
    {
        var network = FantasyNetworkManager.Instance;
        if (network == null || !network.IsCurrentSession(session))
        {
            await FTask.CompletedTask;
            return;
        }

        if (network.RoomId == 0 || network.RoomId != message.RoomId)
        {
            Debug.LogWarning(
                $"[FantasyNetEnemy] 忽略旧房间敌人快照: MessageRoomId={message.RoomId}, " +
                $"RoomId={network.RoomId}");
            await FTask.CompletedTask;
            return;
        }

        network.SetEnemies(message.Enemies, message.Projectiles, message.KilledEnemyIds,
            message.ServerTick);
        await FTask.CompletedTask;
    }
}
#endif
