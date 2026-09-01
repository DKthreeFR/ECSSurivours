#if FANTASY_UNITY
using Fantasy;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;
using UnityEngine;

/// <summary>接收服务端 Wave 快照，并交给网络管理器保存为普通 C# 数据。</summary>
public sealed class G2C_WaveStateMessageHandler : Message<G2C_WaveStateMessage>
{
    /// <summary>
    /// 先校验连接和房间身份，再复制 Wave 状态。
    /// Handler 不直接修改 ECS 或 UI，避免网络回调与 Unity World 生命周期互相耦合。
    /// </summary>
    protected override async FTask Run(Session session, G2C_WaveStateMessage message)
    {
        var network = FantasyNetworkManager.Instance;
        if (network == null || !network.IsCurrentSession(session))
        {
            await FTask.CompletedTask;
            return;
        }

        if (network.RoomId == 0 || network.RoomId != message.RoomId)
        {
            Debug.LogWarning($"[FantasyNetWave] 忽略旧房间 Wave 状态: MessageRoomId={message.RoomId}, RoomId={network.RoomId}");
            await FTask.CompletedTask;
            return;
        }

        network.SetWaveState(message);
        await FTask.CompletedTask;
    }
}
#endif
