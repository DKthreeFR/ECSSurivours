#if FANTASY_UNITY
using Fantasy;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;
using UnityEngine;

/// <summary>接收服务端掉落物完整快照，并交给网络管理器保存。</summary>
public sealed class G2C_LootSnapshotMessageHandler : Message<G2C_LootSnapshotMessage>
{
    /// <summary>校验当前 Session 和房间后复制掉落数据。</summary>
    protected override async FTask Run(Session session, G2C_LootSnapshotMessage message)
    {
        var network = FantasyNetworkManager.Instance;
        if (network == null || !network.IsCurrentSession(session) || message.RoomId != network.RoomId)
        {
            await FTask.CompletedTask;
            return;
        }

        network.SetLoot(message);
        Debug.Log($"[FantasyNetLoot] 收到掉落快照: Drops={message.Drops.Count}");
        await FTask.CompletedTask;
    }
}
#endif
