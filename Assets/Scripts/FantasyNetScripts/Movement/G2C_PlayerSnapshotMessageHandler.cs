#if FANTASY_UNITY
using Fantasy;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;
using UnityEngine;

/// <summary>
/// 接收服务端发送的玩家位置快照，并交给客户端网络管理器保存。
/// </summary>
public sealed class G2C_PlayerSnapshotMessageHandler : Message<G2C_PlayerSnapshotMessage>
{
    /// <summary>
    /// 校验快照属于当前房间后，复制其中的纯值数据。
    /// 本处理器不直接修改 ECS；FantasyNetworkEcsBridge 会在主线程把该纯值快照复制到 ECS Buffer。
    /// </summary>
    /// <param name="session">收到该推送的当前 Fantasy Session。</param>
    /// <param name="message">服务端在一个固定 Tick 后生成的位置快照。</param>
    /// <returns>表示快照处理完成的 Fantasy 异步任务。</returns>
    protected override async FTask Run(Session session, G2C_PlayerSnapshotMessage message)
    {
        var networkManager = FantasyNetworkManager.Instance;

        if (networkManager == null)
        {
            Debug.LogWarning("[FantasyNetMovement] 收到位置快照，但当前没有 FantasyNetworkManager。");
            await FTask.CompletedTask;
            return;
        }

        // 旧房间的延迟消息不能覆盖当前房间的位置数据。
        //确认这个快照属于当前房间
        if (networkManager.RoomId == 0 || networkManager.RoomId != message.RoomId)
        {
            Debug.LogWarning(
                $"[FantasyNetMovement] 忽略旧房间位置快照: MessageRoomId={message.RoomId}, " +
                $"RoomId={networkManager.RoomId}");
            await FTask.CompletedTask;
            return;
        }

        networkManager.SetPositions(message.Players, message.ServerTick);
        await FTask.CompletedTask;
    }
}
#endif
