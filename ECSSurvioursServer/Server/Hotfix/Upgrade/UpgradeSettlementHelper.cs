using Fantasy.Network;

namespace Fantasy;

/// <summary>
/// 管理服务端属性结算阶段和卡牌效果应用。
/// 属性选择是玩家自己的状态：一个玩家选完后可以马上进入商店，不能被其他玩家阻塞。
/// </summary>
public static class UpgradeSettlementHelper
{
    private const int WaitingForSelection = 1;

    /// <summary>
    /// 为当前波次初始化每个玩家自己的属性状态。
    /// PendingUpgradeSelections 为 0 的玩家直接标记完成，后续商店流程会立即接管。
    /// </summary>
    public static bool TryBegin(Room room)
    {
        var waveNumber = room.EnemyWaveIndex + 1;
        if (room.EnemyWaveIndex >= EnemyConstants.Waves.Length - 1 &&
            !EnemyConstants.RepeatLastWave)
        {
            return false;
        }

        // 同一波只初始化一次；阶段仍为 1 时表示至少有一名玩家还在选属性。
        if (room.UpgradeWaveNumber == waveNumber)
        {
            return room.UpgradePhase == WaitingForSelection;
        }

        room.UpgradeWaveNumber = waveNumber;
        room.UpgradePhase = 0;
        var options = UpgradeCardCatalog.GetOptions(room.Id, waveNumber);

        foreach (var member in room.Members.Values)
        {
            member.IsUpgradeReady = member.PendingUpgradeSelections <= 0;
            member.UpgradeOptionCardIds.Clear();
            member.UpgradeRefreshCost = 1;
            member.UpgradeRefreshCount = 0;

            if (!member.IsUpgradeReady)
            {
                foreach (var option in options)
                {
                    member.UpgradeOptionCardIds.Add(option.CardId);
                }

                room.UpgradePhase = WaitingForSelection;
            }
        }

        UpgradeStateBroadcastHelper.Broadcast(room);
        Log.Info($"[Upgrade] Opened: RoomId={room.Id}, Wave={waveNumber}, " +
                 $"WaitingPlayers={CountWaitingPlayers(room)}, Options={options.Count}");
        return true;
    }

    /// <summary>
    /// 根据当前 Session 校验并应用一张属性卡。
    /// 选择完成后立即尝试为该玩家打开商店，不等待其他玩家的属性选择。
    /// </summary>
    public static bool TrySelect(RoomManagerComponent manager, Session session, string cardId,
        out Room room, out RoomPlayer player, out UpgradeCardCatalog.Card card, out uint errorCode)
    {
        room = null!;
        player = null!;
        card = default;
        errorCode = 0;

        if (!manager.TryGetRoomPlayer(session, out room, out player))
        {
            errorCode = RoomErrorCode.NotInRoom;
            return false;
        }

        if (room.UpgradePhase != WaitingForSelection)
        {
            errorCode = RoomErrorCode.UpgradeNotOpen;
            return false;
        }

        if (player.IsUpgradeReady)
        {
            errorCode = RoomErrorCode.UpgradeAlreadySelected;
            return false;
        }

        if (!player.UpgradeOptionCardIds.Contains(cardId) ||
            !UpgradeCardCatalog.TryGet(cardId, out card))
        {
            errorCode = RoomErrorCode.InvalidUpgradeCard;
            return false;
        }

        Apply(player, card);
        player.PendingUpgradeSelections--;
        player.UpgradeOptionCardIds.Clear();
        if (player.PendingUpgradeSelections <= 0)
        {
            player.PendingUpgradeSelections = 0;
            player.IsUpgradeReady = true;
        }
        else
        {
            // 多次升级时，下一次选择仍然由服务端重新生成一组选项。
            foreach (var option in UpgradeCardCatalog.GetOptions(
                room.Id,
                room.UpgradeWaveNumber,
                player.Id,
                player.UpgradeRefreshCount))
            {
                player.UpgradeOptionCardIds.Add(option.CardId);
            }
        }

        if (AreAllPlayersReady(room))
        {
            room.UpgradePhase = 0;
            Log.Info($"[Upgrade] Completed: RoomId={room.Id}, Wave={room.UpgradeWaveNumber}");
        }

        // 先关闭已完成玩家的属性面板，再打开他的商店面板。
        UpgradeStateBroadcastHelper.Broadcast(room);
        ShopSettlementHelper.TryBegin(room);
        return true;
    }

    /// <summary>校验并执行当前成员的属性卡刷新。</summary>
    public static bool TryRefresh(RoomManagerComponent manager, Session session,
        out Room room, out RoomPlayer player, out IReadOnlyList<UpgradeCardCatalog.Card> options,
        out uint errorCode)
    {
        room = null!;
        player = null!;
        options = System.Array.Empty<UpgradeCardCatalog.Card>();
        errorCode = 0;

        if (!manager.TryGetRoomPlayer(session, out room, out player))
        {
            errorCode = RoomErrorCode.NotInRoom;
            return false;
        }

        if (room.UpgradePhase != WaitingForSelection || player.IsUpgradeReady)
        {
            errorCode = RoomErrorCode.UpgradeNotOpen;
            return false;
        }

        var cost = player.UpgradeRefreshCost < 1 ? 1 : player.UpgradeRefreshCost;
        if (player.Gold < cost)
        {
            errorCode = RoomErrorCode.NotEnoughGold;
            return false;
        }

        player.Gold -= cost;
        player.UpgradeRefreshCount++;
        player.UpgradeRefreshCost = NextRefreshCost(cost);
        options = UpgradeCardCatalog.GetOptions(
            room.Id,
            room.UpgradeWaveNumber,
            player.Id,
            player.UpgradeRefreshCount);

        player.UpgradeOptionCardIds.Clear();
        foreach (var option in options)
        {
            player.UpgradeOptionCardIds.Add(option.CardId);
        }

        UpgradeStateBroadcastHelper.Broadcast(room);
        Log.Info($"[Upgrade] Refreshed: RoomId={room.Id}, RoomPlayerId={player.Id}, " +
                 $"Cost={cost}, Gold={player.Gold}, RefreshCount={player.UpgradeRefreshCount}");
        return true;
    }

    /// <summary>计算翻倍后的刷新费用，避免整数溢出。</summary>
    private static int NextRefreshCost(int currentCost)
    {
        return currentCost > int.MaxValue / 2 ? int.MaxValue : currentCost * 2;
    }

    /// <summary>把服务端目录中的属性值写入当前成员的权威运行状态。</summary>
    private static void Apply(RoomPlayer player, UpgradeCardCatalog.Card card)
    {
        switch (card.AttributeType)
        {
            case UpgradeCardCatalog.MoveSpeedAttribute:
                player.MoveSpeed = MathF.Max(0f, player.MoveSpeed + card.AttributeValue);
                break;
            case UpgradeCardCatalog.PickupRangeAttribute:
                player.PickupRange = MathF.Max(0f, player.PickupRange + card.AttributeValue);
                break;
            case UpgradeCardCatalog.PickupSpeedAttribute:
                player.PickupSpeed = MathF.Max(0f, player.PickupSpeed + card.AttributeValue);
                break;
            case UpgradeCardCatalog.MaxHealthAttribute:
                var value = (int)MathF.Round(card.AttributeValue);
                player.MaxHp = Math.Max(0, player.MaxHp + value);
                player.CurrentHp = Math.Min(player.MaxHp, player.CurrentHp + value);
                break;
        }
    }

    /// <summary>判断所有成员是否已经完成自己的全部属性选择。</summary>
    private static bool AreAllPlayersReady(Room room)
    {
        foreach (var member in room.Members.Values)
        {
            if (!member.IsUpgradeReady)
            {
                return false;
            }
        }

        return room.Members.Count > 0;
    }

    /// <summary>统计仍然拥有待选属性次数的成员数量，供日志使用。</summary>
    private static int CountWaitingPlayers(Room room)
    {
        var count = 0;
        foreach (var member in room.Members.Values)
        {
            if (!member.IsUpgradeReady)
            {
                count++;
            }
        }

        return count;
    }
}
