using System.Collections.Generic;
using Fantasy.Network;

namespace Fantasy;

/// <summary>
/// 管理服务端商店阶段、购买和全员继续。
/// 商店面板按玩家独立打开，但下一波仍然要等房间内所有玩家点击继续。
/// </summary>
public static class ShopSettlementHelper
{
    private const int WaitingForShop = 1;
    private const int ShopOptionCount = 4;

    /// <summary>
    /// 为当前波次打开所有已经完成属性选择、且尚未进入商店的玩家。
    /// 没有待选属性的玩家会在这里直接进入商店。
    /// </summary>
    public static bool TryBegin(Room room)
    {
        var waveNumber = room.EnemyWaveIndex + 1;
        if (room.EnemyWaveIndex >= EnemyConstants.Waves.Length - 1 &&
            !EnemyConstants.RepeatLastWave)
        {
            return false;
        }

        if (room.ShopWaveNumber != waveNumber)
        {
            room.ShopWaveNumber = waveNumber;
            room.ShopPhase = WaitingForShop;
            foreach (var member in room.Members.Values)
            {
                member.IsShopReady = false;
                member.IsShopOpen = false;
                member.ShopOptionCardIds.Clear();
                member.LockedShopCardIds.Clear();
                member.ShopRefreshCost = 1;
                member.ShopRefreshCount = 0;
                member.ShopPurchaseCount = 0;
            }
        }
        else if (AllPlayersFinished(room))
        {
            // 所有人已经完成商店时不重新打开上一波的面板。
            room.ShopPhase = 0;
            return false;
        }
        else
        {
            room.ShopPhase = WaitingForShop;
        }

        var opened = false;
        foreach (var member in room.Members.Values)
        {
            if (member.IsUpgradeReady && !member.IsShopReady && !member.IsShopOpen)
            {
                OpenForPlayerInternal(room, member);
                opened = true;
            }
        }

        if (opened)
        {
            ShopStateBroadcastHelper.Broadcast(room);
            Log.Info($"[Shop] Opened: RoomId={room.Id}, Wave={waveNumber}, " +
                     $"OpenedPlayers={CountOpenedPlayers(room)}/{room.Members.Count}");
        }

        return opened;
    }

    /// <summary>
    /// 立即为一名刚完成属性选择的玩家打开商店。
    /// </summary>
    public static bool OpenForPlayer(Room room, RoomPlayer player)
    {
        if (room.ShopWaveNumber != room.EnemyWaveIndex + 1)
        {
            room.ShopWaveNumber = room.EnemyWaveIndex + 1;
        }

        room.ShopPhase = WaitingForShop;
        if (!player.IsUpgradeReady || player.IsShopReady || player.IsShopOpen)
        {
            return false;
        }

        OpenForPlayerInternal(room, player);
        ShopStateBroadcastHelper.Broadcast(room);
        return true;
    }

    /// <summary>校验并执行当前成员的商店卡刷新。</summary>
    public static bool TryRefresh(RoomManagerComponent manager, Session session,
        out Room room, out RoomPlayer player, out IReadOnlyList<ShopCardCatalog.Card> options,
        out uint errorCode)
    {
        room = null!;
        player = null!;
        options = System.Array.Empty<ShopCardCatalog.Card>();
        errorCode = 0;

        if (!TryGetOpenPlayer(manager, session, out room, out player, out errorCode))
        {
            return false;
        }

        var cost = player.ShopRefreshCost < 1 ? 1 : player.ShopRefreshCost;
        if (player.Gold < cost)
        {
            errorCode = RoomErrorCode.NotEnoughGold;
            return false;
        }

        player.Gold -= cost;
        player.ShopRefreshCount++;
        player.ShopRefreshCost = NextRefreshCost(cost);
        options = RebuildOptions(room, player, player.ShopRefreshCount);

        ShopStateBroadcastHelper.Broadcast(room);
        Log.Info($"[Shop] Refreshed: RoomId={room.Id}, RoomPlayerId={player.Id}, " +
                 $"Cost={cost}, Gold={player.Gold}, RefreshCount={player.ShopRefreshCount}");
        return true;
    }

    /// <summary>校验并购买当前成员的商店卡。</summary>
    public static bool TryPurchase(RoomManagerComponent manager, Session session, string cardId,
        out Room room, out RoomPlayer player, out ShopCardCatalog.Card card, out uint errorCode)
    {
        room = null!;
        player = null!;
        card = default;
        errorCode = 0;
        RoomWeaponState? weapon = null;

        if (!TryGetOpenPlayer(manager, session, out room, out player, out errorCode))
        {
            return false;
        }

        if (!player.ShopOptionCardIds.Contains(cardId) ||
            !ShopCardCatalog.TryGet(cardId, out card) ||
            !ShopCardCatalog.IsShopCard(card.EffectType))
        {
            errorCode = RoomErrorCode.InvalidShopCard;
            return false;
        }

        if (card.EffectType == ShopCardCatalog.WeaponEffectType)
        {
            foreach (var ownedWeapon in player.Weapons)
            {
                if (ownedWeapon.WeaponId == card.CardId)
                {
                    weapon = ownedWeapon;
                    break;
                }
            }

            if (weapon == null)
            {
                if (player.Weapons.Count >= 6 ||
                    !ShopCardCatalog.TryCreateWeapon(card.CardId, out var createdWeapon))
                {
                    errorCode = RoomErrorCode.InvalidShopCard;
                    return false;
                }

                weapon = createdWeapon;
            }
        }

        if (player.Gold < card.Price)
        {
            errorCode = RoomErrorCode.NotEnoughGold;
            return false;
        }

        player.Gold -= card.Price;
        if (card.EffectType == ShopCardCatalog.WeaponEffectType)
        {
            if (player.Weapons.Contains(weapon!))
            {
                if (!ShopCardCatalog.UpgradeWeapon(weapon!))
                {
                    player.Gold += card.Price;
                    errorCode = RoomErrorCode.InvalidShopCard;
                    return false;
                }
            }
            else
            {
                player.Weapons.Add(weapon!);
            }
        }
        else
        {
            Apply(player, card);
        }
        player.ShopOptionCardIds.Remove(cardId);
        player.LockedShopCardIds.Remove(cardId);

        // 单机商店购买后会立即补牌，联机也由服务端执行同样的规则。
        // 这里按“免费刷新”处理：所有未锁定牌重新抽取，锁定牌保留，
        // 但不扣金币、不增加手动刷新费用或次数。
        player.ShopPurchaseCount++;
        RebuildOptions(room, player, player.ShopRefreshCount + player.ShopPurchaseCount);

        ShopStateBroadcastHelper.Broadcast(room);
        if (card.EffectType == ShopCardCatalog.WeaponEffectType)
        {
            // 商店消息只属于每位玩家自己的面板；远端武器表现读取的是房间成员快照。
            // 因此购买武器后还要广播房间状态，其他客户端才会立即获知新武器或新等级。
            RoomStateBroadcastHelper.Broadcast(room);
        }
        return true;
    }

    /// <summary>切换当前成员一张商店卡的锁定状态。</summary>
    public static bool TryToggleLock(RoomManagerComponent manager, Session session, int index,
        out Room room, out RoomPlayer player, out bool isLocked, out uint errorCode)
    {
        room = null!;
        player = null!;
        isLocked = false;
        errorCode = 0;

        if (!TryGetOpenPlayer(manager, session, out room, out player, out errorCode))
        {
            return false;
        }

        if (index < 0 || index >= player.ShopOptionCardIds.Count)
        {
            errorCode = RoomErrorCode.InvalidShopCard;
            return false;
        }

        var cardId = player.ShopOptionCardIds[index];
        if (!ShopCardCatalog.TryGet(cardId, out var card) || !ShopCardCatalog.IsShopCard(card.EffectType))
        {
            errorCode = RoomErrorCode.InvalidShopCard;
            return false;
        }

        if (!player.LockedShopCardIds.Add(cardId))
        {
            player.LockedShopCardIds.Remove(cardId);
        }

        isLocked = player.LockedShopCardIds.Contains(cardId);
        ShopStateBroadcastHelper.Broadcast(room);
        return true;
    }

    /// <summary>记录当前成员点击继续，并在全员完成属性和商店后关闭阶段。</summary>
    public static bool TryContinue(RoomManagerComponent manager, Session session,
        out Room room, out RoomPlayer player)
    {
        room = null!;
        player = null!;
        uint errorCode;
        if (!TryGetOpenPlayer(manager, session, out room, out player, out errorCode))
        {
            return false;
        }

        player.IsShopReady = true;
        if (AllPlayersFinished(room))
        {
            room.ShopPhase = 0;
            foreach (var member in room.Members.Values)
            {
                member.IsShopOpen = false;
            }

            Log.Info($"[Shop] Completed: RoomId={room.Id}, Wave={room.ShopWaveNumber}");
        }

        ShopStateBroadcastHelper.Broadcast(room);
        return true;
    }

    /// <summary>应用商店卡携带的多条属性效果。</summary>
    private static void Apply(RoomPlayer player, ShopCardCatalog.Card card)
    {
        foreach (var effect in card.Effects)
        {
            switch (effect.AttributeType)
            {
                case UpgradeCardCatalog.MoveSpeedAttribute:
                    player.MoveSpeed = MathF.Max(0f, player.MoveSpeed + effect.Value);
                    break;
                case UpgradeCardCatalog.PickupRangeAttribute:
                    player.PickupRange = MathF.Max(0f, player.PickupRange + effect.Value);
                    break;
                case UpgradeCardCatalog.PickupSpeedAttribute:
                    player.PickupSpeed = MathF.Max(0f, player.PickupSpeed + effect.Value);
                    break;
                case UpgradeCardCatalog.MaxHealthAttribute:
                    var value = (int)MathF.Round(effect.Value);
                    player.MaxHp = Math.Max(0, player.MaxHp + value);
                    player.CurrentHp = Math.Clamp(player.CurrentHp + value, 0, player.MaxHp);
                    break;
            }
        }
    }

    /// <summary>首次打开指定玩家的商店并生成其本轮卡牌列表。</summary>
    private static void OpenForPlayerInternal(Room room, RoomPlayer player)
    {
        player.IsShopReady = false;
        player.IsShopOpen = true;
        player.ShopOptionCardIds.Clear();
        player.LockedShopCardIds.Clear();
        RebuildOptions(room, player, 0);
    }

    /// <summary>重抽未锁定卡，保持锁定卡并补足商店卡位。</summary>
    private static IReadOnlyList<ShopCardCatalog.Card> RebuildOptions(
        Room room, RoomPlayer player, int sequence)
    {
        var lockedOptions = new List<string>();
        foreach (var cardId in player.ShopOptionCardIds)
        {
            if (player.LockedShopCardIds.Contains(cardId))
            {
                lockedOptions.Add(cardId);
            }
        }

        player.ShopOptionCardIds.Clear();
        player.ShopOptionCardIds.AddRange(lockedOptions);

        var options = ShopCardCatalog.GetOptions(
            room.Id,
            room.ShopWaveNumber,
            player.Id,
            sequence);

        foreach (var option in options)
        {
            if (player.ShopOptionCardIds.Count >= ShopOptionCount)
            {
                break;
            }

            if (!ShopCardCatalog.IsShopCard(option.EffectType) ||
                player.ShopOptionCardIds.Contains(option.CardId))
            {
                continue;
            }

            player.ShopOptionCardIds.Add(option.CardId);
        }

        player.LockedShopCardIds.IntersectWith(player.ShopOptionCardIds);
        return GetCurrentOptions(player);
    }

    /// <summary>按玩家当前 ID 列表生成刷新 RPC 需要返回的完整卡牌集合。</summary>
    private static IReadOnlyList<ShopCardCatalog.Card> GetCurrentOptions(RoomPlayer player)
    {
        var result = new List<ShopCardCatalog.Card>(player.ShopOptionCardIds.Count);
        foreach (var cardId in player.ShopOptionCardIds)
        {
            if (ShopCardCatalog.TryGet(cardId, out var card))
            {
                result.Add(card);
            }
        }

        return result;
    }

    /// <summary>从当前 Session 获取仍可操作商店的权威成员。</summary>
    private static bool TryGetOpenPlayer(RoomManagerComponent manager, Session session,
        out Room room, out RoomPlayer player, out uint errorCode)
    {
        room = null!;
        player = null!;
        errorCode = 0;
        if (!manager.TryGetRoomPlayer(session, out room, out player))
        {
            errorCode = RoomErrorCode.NotInRoom;
            return false;
        }

        if (room.ShopPhase == WaitingForShop && player.IsShopOpen && !player.IsShopReady)
        {
            return true;
        }

        errorCode = RoomErrorCode.ShopNotOpen;
        return false;
    }

    /// <summary>计算翻倍后的刷新费用，避免整数溢出。</summary>
    private static int NextRefreshCost(int currentCost)
    {
        return currentCost > int.MaxValue / 2 ? int.MaxValue : currentCost * 2;
    }

    /// <summary>只有完成属性选择并点击商店继续的成员才算完成本阶段。</summary>
    private static bool AllPlayersFinished(Room room)
    {
        foreach (var member in room.Members.Values)
        {
            if (!member.IsUpgradeReady || !member.IsShopReady)
            {
                return false;
            }
        }

        return room.Members.Count > 0;
    }

    /// <summary>统计已经打开商店的成员数量，供日志使用。</summary>
    private static int CountOpenedPlayers(Room room)
    {
        var count = 0;
        foreach (var member in room.Members.Values)
        {
            if (member.IsShopOpen)
            {
                count++;
            }
        }

        return count;
    }
}
