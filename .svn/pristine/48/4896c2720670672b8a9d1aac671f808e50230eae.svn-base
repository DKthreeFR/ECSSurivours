using Fantasy.Network;

namespace Fantasy;

/// <summary>广播房间内每个成员自己的商店状态。</summary>
public static class ShopStateBroadcastHelper
{
    /// <summary>向每个 Session 发送卡牌、金币和全员继续进度。</summary>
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

            var message = G2C_ShopStateMessage.Create();
            message.RoomId = room.Id;
            message.WaveNumber = room.ShopWaveNumber;
            // 面板是否可见与是否可交互分开：已点击继续的玩家仍要看到面板，
            // 直到房间内所有玩家都完成商店后才统一关闭。
            message.IsOpen = room.ShopPhase == 1 && member.IsShopOpen;
            message.IsReady = member.IsShopReady;
            message.Gold = member.Gold;
            message.ReadyPlayers = readyPlayers;
            message.TotalPlayers = room.Members.Count;
            message.RefreshCost = member.ShopRefreshCost;
            message.RefreshCount = member.ShopRefreshCount;

            if (message.IsOpen)
            {
                foreach (var cardId in member.ShopOptionCardIds)
                {
                    if (!ShopCardCatalog.TryGet(cardId, out var card))
                    {
                        continue;
                    }

                    // 商店只广播 Item/Weapon；属性卡必须由 Upgrade 模块单独广播。
                    if (!ShopCardCatalog.IsShopCard(card.EffectType))
                    {
                        continue;
                    }

                    var state = ShopCardState.Create();
                    state.CardId = card.CardId;
                    state.EffectType = card.EffectType;
                    state.Price = card.Price;
                    state.WeaponId = card.EffectType == ShopCardCatalog.WeaponEffectType
                        ? card.CardId
                        : string.Empty;
                    state.IsLocked = member.LockedShopCardIds.Contains(card.CardId);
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

    /// <summary>统计已经点击商店继续的成员数量。</summary>
    public static int CountReadyPlayers(Room room)
    {
        var count = 0;
        foreach (var member in room.Members.Values)
        {
            if (member.IsShopReady)
            {
                count++;
            }
        }

        return count;
    }
}
