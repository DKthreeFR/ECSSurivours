#if FANTASY_UNITY
using Fantasy;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;
using UnityEngine;

/// <summary>接收服务端确认的掉落拾取事件，交给客户端 ECS 做表现。</summary>
public sealed class G2C_LootPickedMessageHandler : Message<G2C_LootPickedMessage>
{
    /// <summary>校验当前 Session 和房间后复制拾取事件。</summary>
    protected override async FTask Run(Session session, G2C_LootPickedMessage message)
    {
        var network = FantasyNetworkManager.Instance;
        if (network != null && network.IsCurrentSession(session) &&
            message.RoomId == network.RoomId)
        {
            network.AddLootPicked(message);
            Debug.Log($"[FantasyNetLoot] 玩家拾取确认: DropId={message.DropId}, " +
                      $"RoomPlayerId={message.RoomPlayerId}");
        }

        await FTask.CompletedTask;
    }
}
#endif
