using Fantasy.Network;

namespace Fantasy;

/// <summary>把每个成员自己的属性卡选项发送给对应 Session。</summary>
public static class UpgradeStateBroadcastHelper
{
    /// <summary>向每个 Session 发送该成员自己的选项和当前完成进度。</summary>
    public static void Broadcast(Room room)
    {
        var readyPlayers = CountReadyPlayers(room);

        foreach (var member in room.Members.Values)
        {
            var session = member.Session.Value;
            if (session == null || session.IsDisposed)
            {
                continue;
            }

            var message = G2C_UpgradeStateMessage.Create();
            message.RoomId = room.Id;
            message.WaveNumber = room.UpgradeWaveNumber;
            message.IsOpen = room.UpgradePhase == 1 && !member.IsUpgradeReady;
            message.ReadyPlayers = readyPlayers;
            message.TotalPlayers = room.Members.Count;
            message.Gold = member.Gold;
            message.RefreshCost = member.UpgradeRefreshCost;
            message.RefreshCount = member.UpgradeRefreshCount;

            if (message.IsOpen)
            {
                foreach (var cardId in member.UpgradeOptionCardIds)
                {
                    if (!UpgradeCardCatalog.TryGet(cardId, out var card))
                    {
                        continue;
                    }

                    var state = UpgradeCardState.Create();
                    state.CardId = card.CardId;
                    state.EffectType = UpgradeCardCatalog.AttributeEffectType;
                    state.AttributeType = card.AttributeType;
                    state.AttributeValue = card.AttributeValue;
                    message.Options.Add(state);
                }
            }

            try
            {
                session.Send(message);
            }
            finally
            {
                message.Dispose();
            }
        }
    }

    /// <summary>统计已经完成当前属性选择的成员数量。</summary>
    public static int CountReadyPlayers(Room room)
    {
        var count = 0;
        foreach (var member in room.Members.Values)
        {
            if (member.IsUpgradeReady)
            {
                count++;
            }
        }

        return count;
    }
}
