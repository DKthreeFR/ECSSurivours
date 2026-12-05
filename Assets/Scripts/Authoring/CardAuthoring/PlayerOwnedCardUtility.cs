using Unity.Entities;

/// <summary>
/// 从玩家烘焙的卡池登记已拥有卡牌，供单机和联机商店背包共用。
/// </summary>
public static class PlayerOwnedCardUtility
{
    public const int MaxWeaponSlots = 6;
    public const int MaxItemSlots = 10;

    /// <summary>UI 和单机购买共用栏位规则，已有武器升级不额外占位。</summary>
    public static bool HasAvailableSlot(Entity player, ShopCardOption card, EntityManager manager)
    {
        if (card.EffectType == UpgradeCardEffectType.Weapon &&
            WeaponCardEffectRegistry.HasWeapon(player, card.WeaponId.ToString(), manager)) return true;
        var count = 0;
        foreach (var owned in manager.GetBuffer<PlayerOwnedCard>(player, true))
            if (owned.EffectType == card.EffectType) count++;
        return card.EffectType == UpgradeCardEffectType.Weapon
            ? count < MaxWeaponSlots : count < MaxItemSlots;
    }

    /// <summary>按武器稳定 ID 找到初始武器对应的拥有记录。</summary>
    public static bool TryGetInitialWeaponRecord(
        Entity cardPoolEntity,
        string weaponId,
        EntityManager entityManager,
        out PlayerOwnedCard record)
    {
        record = default;
        if (cardPoolEntity == Entity.Null || string.IsNullOrEmpty(weaponId) ||
            !entityManager.Exists(cardPoolEntity) ||
            !entityManager.HasBuffer<UpgradeCardPoolEntry>(cardPoolEntity))
        {
            return false;
        }

        var pool = entityManager.GetBuffer<UpgradeCardPoolEntry>(cardPoolEntity);
        for (var index = 0; index < pool.Length; index++)
        {
            var card = pool[index];
            if (card.EffectType != UpgradeCardEffectType.Weapon ||
                card.WeaponId.ToString() != weaponId)
            {
                continue;
            }

            record = ToOwnedCard(card);
            return true;
        }

        return false;
    }

    /// <summary>按服务端确认的卡牌 ID登记一次购买结果。</summary>
    public static bool AddPurchasedCard(
        Entity player,
        string cardId,
        EntityManager entityManager)
    {
        if (player == Entity.Null || string.IsNullOrEmpty(cardId) ||
            !entityManager.Exists(player) ||
            !entityManager.HasBuffer<PlayerOwnedCard>(player) ||
            !entityManager.HasBuffer<UpgradeCardPoolEntry>(player))
        {
            return false;
        }

        var pool = entityManager.GetBuffer<UpgradeCardPoolEntry>(player);
        for (var index = 0; index < pool.Length; index++)
        {
            var card = pool[index];
            if (card.CardId.ToString() != cardId ||
                (card.EffectType != UpgradeCardEffectType.Weapon &&
                 card.EffectType != UpgradeCardEffectType.Item))
            {
                continue;
            }

            var owned = entityManager.GetBuffer<PlayerOwnedCard>(player);
            if (card.EffectType == UpgradeCardEffectType.Weapon &&
                ContainsWeapon(owned, card))
            {
                return false;
            }

            owned.Add(ToOwnedCard(card));
            return true;
        }

        return false;
    }

    /// <summary>把卡池数据转换成 UI 背包需要的最小记录。</summary>
    private static PlayerOwnedCard ToOwnedCard(UpgradeCardPoolEntry card)
    {
        return new PlayerOwnedCard
        {
            EffectType = card.EffectType,
            CardId = card.CardId,
            DisplayName = card.DisplayName,
            CardConfigEntity = card.CardConfigEntity,
        };
    }

    /// <summary>武器重复购买只升级，不重复占用背包栏位。</summary>
    private static bool ContainsWeapon(
        DynamicBuffer<PlayerOwnedCard> owned,
        UpgradeCardPoolEntry card)
    {
        for (var index = 0; index < owned.Length; index++)
        {
            var item = owned[index];
            if (item.EffectType != UpgradeCardEffectType.Weapon)
            {
                continue;
            }

            if (item.CardId.Equals(card.CardId) || item.DisplayName.Equals(card.DisplayName))
            {
                return true;
            }
        }

        return false;
    }
}
