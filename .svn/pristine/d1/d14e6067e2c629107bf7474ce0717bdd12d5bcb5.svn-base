using System.Collections.Generic;
using Fantasy.Async;
using Unity.Entities;
using UnityEngine;

// 商店的 ECS-to-UI Bridge。
// 读取商店卡牌、金币、已购物品和武器状态；把点击转换为 PlayerShopCommand。
public sealed class UpgradeShopPanelBridge : MonoBehaviour
{
    [SerializeField] private UpgradeShopPanelView view;

    private UpgradeShopPanelViewModel viewModel;
    private World world;
    private EntityQuery playerQuery;
    private bool queryCreated;
    private bool networkPurchaseInProgress;
    private bool networkRefreshInProgress;
    private bool networkLockInProgress;

    // UIManager 从 YooAsset 加载子资源后注入 View。
    public void Configure(
        GameObject weaponPrefab,
        GameObject itemPrefab,
        GameObject slotPrefab)
    {
        // UIManager 可能在本组件 Awake 前调用 Configure，因此这里必须主动缓存 View。
        view ??= GetComponent<UpgradeShopPanelView>();
        view?.Configure(weaponPrefab, itemPrefab, slotPrefab);
    }

    private void Awake()
    {
        view ??= GetComponent<UpgradeShopPanelView>();
        viewModel = new UpgradeShopPanelViewModel();
        view?.Bind(viewModel);
        viewModel.BuyRequested += RequestBuy;
        viewModel.LockToggleRequested += ToggleLock;
        viewModel.RefreshRequested += RequestRefresh;
        viewModel.ContinueRequested += RequestContinue;
    }

    private void Update()
    {
        Refresh();
    }

    /// <summary>统一刷新联机或单机商店，避免两个入口维护不同分支。</summary>
    private void Refresh()
    {
        if (TryGetNetworkShop(out var networkShop))
        {
            RefreshFromNetwork(networkShop);
            return;
        }

        RefreshFromEcs();
    }

    public void ShowFromEcs()
    {
        Refresh();
    }

    public void HidePanel()
    {
        viewModel?.SetState(null, null, null, 0, 1, false);
    }

    private void RequestBuy(int index)
    {
        if (TryGetNetworkShop(out var networkShop))
        {
            if (!networkShop.IsReady && !networkPurchaseInProgress &&
                index >= 0 && index < networkShop.Options.Count)
            {
                PurchaseNetworkCardAsync(networkShop.Options[index].CardId).Coroutine();
            }

            return;
        }

        if (TryGetPlayer(out var player))
            PlayerShopCommands.RequestPurchase(player, index, world.EntityManager);
    }

    private void ToggleLock(int index)
    {
        if (TryGetNetworkShop(out var networkShop))
        {
            if (!networkLockInProgress && networkShop.IsOpen && !networkShop.IsReady &&
                index >= 0 && index < networkShop.Options.Count)
            {
                ToggleNetworkLockAsync(index).Coroutine();
            }

            return;
        }

        if (TryGetPlayer(out var player))
            PlayerShopCommands.ToggleLock(player, index, world.EntityManager);
    }

    /// <summary>提交联机商店锁定意图；锁定结果由服务端快照同步回 UI。</summary>
    private async FTask ToggleNetworkLockAsync(int index)
    {
        networkLockInProgress = true;
        try
        {
            var manager = FantasyNetworkManager.Instance;
            if (manager == null)
            {
                return;
            }

            using var response = await manager.ToggleShopLock(index);
            if (response == null || response.ErrorCode != 0)
            {
                Debug.LogWarning($"[FantasyNetShop] 锁定切换失败: Index={index}, ErrorCode={response?.ErrorCode}");
            }
        }
        finally
        {
            networkLockInProgress = false;
        }
    }

    private void RequestRefresh()
    {
        if (TryGetNetworkShop(out var networkShop))
        {
            if (!networkRefreshInProgress && networkShop.IsOpen && !networkShop.IsReady &&
                networkShop.Gold >= networkShop.RefreshCost)
            {
                RefreshNetworkCardsAsync().Coroutine();
            }

            return;
        }

        if (TryGetPlayer(out var player))
            PlayerShopCommands.RequestRefresh(player, world.EntityManager);
    }

    private void RequestContinue()
    {
        if (TryGetNetworkShop(out var networkShop))
        {
            if (!networkShop.IsReady)
            {
                FantasyNetworkManager.Instance?.ContinueShop();
            }

            return;
        }

        if (TryGetPlayer(out var player))
            PlayerShopCommands.RequestContinue(player, world.EntityManager);
    }

    private void RefreshFromEcs()
    {
        if (!TryGetPlayer(out var player)) return;
        var entityManager = world.EntityManager;
        if (!entityManager.HasComponent<PlayerShopState>(player) ||
            !entityManager.HasComponent<PlayerShopRefreshState>(player) ||
            !entityManager.HasComponent<PlayerGold>(player)) return;

        var shopState = entityManager.GetComponentData<PlayerShopState>(player);
        var refreshState = entityManager.GetComponentData<PlayerShopRefreshState>(player);
        var gold = entityManager.GetComponentData<PlayerGold>(player);
        var options = entityManager.GetBuffer<ShopCardOption>(player);
        var cards = new List<ShopCardViewModel>(options.Length);
        for (var index = 0; index < options.Length; index++)
        {
            var option = options[index];
            var isWeapon = option.EffectType == UpgradeCardEffectType.Weapon;
            // CardDescriptionText 始终显示卡牌通用描述；道具的专用效果描述单独放到 CardEffectText。
            var description = CardDescriptionReplace.GetCardDescription(ToUpgradeOption(option));
            var effectDescription = isWeapon
                ? GetWeaponEffectDescription(player, option, entityManager)
                : CardDescriptionReplace.GetItemDescription(ToUpgradeOption(option));
            var hasSlot = HasAvailableSlot(player, option, entityManager);
            cards.Add(new ShopCardViewModel(
                option.CardId.ToString(),
                GetCardName(option),
                description,
                effectDescription,
                GetIcon(option.CardConfigEntity, entityManager),
                option.Price,
                isWeapon,
                option.IsLocked,
                shopState.IsOpen && gold.Value >= option.Price && hasSlot));
        }

        GetOwnedIcons(player, entityManager, out var weaponIcons, out var itemIcons);

        viewModel.SetState(cards, weaponIcons, itemIcons, gold.Value,
            refreshState.CurrentCost, shopState.IsOpen);
    }

    /// <summary>把服务端商店快照转换成现有商店 ViewModel。</summary>
    private void RefreshFromNetwork(NetworkShopSnapshot snapshot)
    {
        if (!TryGetPlayer(out var player))
        {
            return;
        }

        var entityManager = world.EntityManager;
        var cards = new List<ShopCardViewModel>(snapshot.Options.Count);
        foreach (var networkOption in snapshot.Options)
        {
            var option = FindLocalCard(networkOption, player, entityManager);
            var isWeapon = option.EffectType == UpgradeCardEffectType.Weapon;
            var description = CardDescriptionReplace.GetCardDescription(ToUpgradeOption(option));
            // 与单机商店保持同一套武器描述规则：
            // 没有武器时显示基础描述；已有武器时显示“当前值 -> 升级后值”。
            // 联机购买结果会先写回本地 ECS，再由下一次刷新重新计算描述。
            var effectDescription = isWeapon
                ? GetWeaponEffectDescription(player, option, entityManager)
                : CardDescriptionReplace.GetItemDescription(ToUpgradeOption(option));
            cards.Add(new ShopCardViewModel(
                networkOption.CardId,
                GetCardName(option),
                description,
                effectDescription,
                GetIcon(option.CardConfigEntity, entityManager),
                networkOption.Price,
                isWeapon,
                networkOption.IsLocked,
                // 武器卡现在由服务端完整支持：首次购买获得武器，再次购买升级武器。
                // 客户端只根据金币和商店状态控制按钮显示，最终栏位、价格和合法性仍由服务端校验。
                snapshot.IsOpen && !snapshot.IsReady && snapshot.Gold >= networkOption.Price,
                !snapshot.IsReady));
        }

        // 背包只显示当前客户端本地玩家的拥有记录，远端玩家不应污染本地商店 UI。
        GetOwnedIcons(player, entityManager, out var weaponIcons, out var itemIcons);
        viewModel.SetState(cards, weaponIcons, itemIcons, snapshot.Gold, snapshot.RefreshCost,
            snapshot.IsOpen, !snapshot.IsReady);
    }

    /// <summary>向服务端提交商店刷新意图；金币和新卡牌以服务端响应为准。</summary>
    private async FTask RefreshNetworkCardsAsync()
    {
        networkRefreshInProgress = true;
        try
        {
            var manager = FantasyNetworkManager.Instance;
            if (manager == null)
            {
                return;
            }

            using var response = await manager.RefreshShopCards();
            if (response == null || response.ErrorCode != 0)
            {
                Debug.LogWarning($"[FantasyNetShop] 刷新失败: ErrorCode={response?.ErrorCode}");
                return;
            }

            manager.ApplyShopRefresh(response);
            SetLocalGold(response.Gold);
        }
        finally
        {
            networkRefreshInProgress = false;
        }
    }

    /// <summary>提交购买 RPC，并把服务端返回的数值应用到本地 ECS。</summary>
    private async FTask PurchaseNetworkCardAsync(string cardId)
    {
        if (networkPurchaseInProgress)
        {
            return;
        }

        networkPurchaseInProgress = true;
        try
        {
            var manager = FantasyNetworkManager.Instance;
            if (manager == null)
            {
                return;
            }

            using var response = await manager.PurchaseShopCard(cardId);
            if (response == null || response.ErrorCode != 0)
            {
                Debug.LogWarning($"[FantasyNetShop] 购买失败: CardId={cardId}, ErrorCode={response?.ErrorCode}");
                return;
            }

            if (TryGetPlayer(out var player))
            {
                NetworkRuntimeStatsApplier.Apply(
                    player,
                    response.MaxHp,
                    response.CurrentHp,
                    response.MoveSpeed,
                    response.PickupRange,
                    response.PickupSpeed);

                var entityManager = world.EntityManager;
                SetLocalGold(response.Gold);

                NetworkWeaponRuntimeApplier.Apply(player, response.Weapons.ConvertAll(item =>
                    new NetworkWeaponRuntimeSnapshot(item.WeaponId, item.Level, item.AttackDamage,
                        item.Cooldown, item.DetectionSize, item.BulletMoveSpeed, item.RotationSpeed,
                        item.OrbitDistance, item.OrbitCount, item.AttackRange)));

                // 服务端确认购买后登记卡牌；下一次 UI 刷新即可显示对应图标。
                var confirmedCardId = string.IsNullOrEmpty(response.CardId)
                    ? cardId
                    : response.CardId;
                PlayerOwnedCardUtility.AddPurchasedCard(player, confirmedCardId, entityManager);
            }
        }
        finally
        {
            networkPurchaseInProgress = false;
        }
    }

    /// <summary>把服务端返回的金币写回本地玩家 ECS。</summary>
    private void SetLocalGold(int value)
    {
        if (!TryGetPlayer(out var player) || !world.EntityManager.HasComponent<PlayerGold>(player))
        {
            return;
        }

        var gold = world.EntityManager.GetComponentData<PlayerGold>(player);
        gold.Value = value;
        world.EntityManager.SetComponentData(player, gold);
    }

    /// <summary>从本地烘焙卡池补充图标、名称和描述，价格始终采用服务端快照。</summary>
    private static ShopCardOption FindLocalCard(
        NetworkShopOptionSnapshot networkOption,
        Entity player,
        EntityManager entityManager)
    {
        var option = new ShopCardOption
        {
            CardId = new Unity.Collections.FixedString64Bytes(networkOption.CardId),
            EffectType = (UpgradeCardEffectType)networkOption.EffectType,
            Price = networkOption.Price,
        };

        if (!entityManager.HasBuffer<UpgradeCardPoolEntry>(player))
        {
            return option;
        }

        var pool = entityManager.GetBuffer<UpgradeCardPoolEntry>(player);
        foreach (var card in pool)
        {
            if (!card.CardId.ToString().Equals(networkOption.CardId, System.StringComparison.Ordinal))
            {
                continue;
            }

            option.EffectType = card.EffectType;
            option.AttributeType = card.AttributeType;
            option.AttributeValue = card.AttributeValue;
            option.DisplayName = card.DisplayName;
            option.Description = card.Description;
            option.ItemDescription = card.ItemDescription;
            option.WeaponId = card.WeaponId;
            option.CardConfigEntity = card.CardConfigEntity;
            option.WeaponBaseDescription = card.WeaponBaseDescription;
            option.WeaponUpgradeDescription = card.WeaponUpgradeDescription;
            break;
        }

        return option;
    }

    /// <summary>判断当前是否已经收到服务端商店状态。</summary>
    private static bool TryGetNetworkShop(out NetworkShopSnapshot snapshot)
    {
        var manager = FantasyNetworkManager.Instance;
        snapshot = manager?.Shop;
        return manager != null && manager.RoomId != 0 && snapshot != null;
    }

    private static bool HasAvailableSlot(Entity player, ShopCardOption option, EntityManager entityManager)
    {
        if (option.EffectType == UpgradeCardEffectType.Weapon &&
            WeaponCardEffectRegistry.HasWeapon(player, option.WeaponId.ToString(), entityManager))
            return true;

        var owned = entityManager.GetBuffer<PlayerOwnedCard>(player);
        var count = 0;
        for (var index = 0; index < owned.Length; index++)
            if (owned[index].EffectType == option.EffectType) count++;
        return option.EffectType == UpgradeCardEffectType.Weapon ? count < 6 : count < 10;
    }

    private static Sprite GetIcon(Entity configEntity, EntityManager entityManager)
    {
        if (configEntity == Entity.Null || !entityManager.Exists(configEntity) ||
            !entityManager.HasComponent<CardPresentationConfig>(configEntity)) return null;
        return entityManager.GetComponentData<CardPresentationConfig>(configEntity).Icon.Value;
    }

    /// <summary>从本地玩家拥有 Buffer 分离出武器栏和道具栏图标。</summary>
    private static void GetOwnedIcons(
        Entity player,
        EntityManager entityManager,
        out List<Sprite> weaponIcons,
        out List<Sprite> itemIcons)
    {
        weaponIcons = new List<Sprite>();
        itemIcons = new List<Sprite>();
        if (!entityManager.HasBuffer<PlayerOwnedCard>(player))
        {
            return;
        }

        var owned = entityManager.GetBuffer<PlayerOwnedCard>(player);
        for (var index = 0; index < owned.Length; index++)
        {
            var icon = GetIcon(owned[index].CardConfigEntity, entityManager);
            if (owned[index].EffectType == UpgradeCardEffectType.Weapon)
            {
                weaponIcons.Add(icon);
            }
            else if (owned[index].EffectType == UpgradeCardEffectType.Item)
            {
                itemIcons.Add(icon);
            }
        }
    }

    private static string GetCardName(ShopCardOption option)
    {
        var name = option.DisplayName.ToString();
        return string.IsNullOrEmpty(name) ? option.CardId.ToString() : name;
    }

    private static string GetWeaponEffectDescription(Entity player, ShopCardOption option, EntityManager entityManager)
    {
        var converted = ToUpgradeOption(option);
        var hasWeapon = WeaponCardEffectRegistry.HasWeapon(player, option.WeaponId.ToString(), entityManager);
        if (!hasWeapon) return CardDescriptionReplace.GetWeaponBaseDescription(converted, entityManager);

        var template = option.WeaponUpgradeDescription.ToString();
        if (string.IsNullOrWhiteSpace(template)) return CardDescriptionReplace.GetCardDescription(converted);
        return WeaponCardEffectRegistry.TryGetUpgradeDescriptionValues(player, converted, entityManager, out var values)
            ? CardDescriptionReplace.ReplacePlaceholders(template, values)
            : template;
    }

    private static UpgradeCardOption ToUpgradeOption(ShopCardOption option) => new UpgradeCardOption
    {
        EffectType = option.EffectType,
        AttributeType = option.AttributeType,
        AttributeValue = option.AttributeValue,
        Price = option.Price,
        CardId = option.CardId,
        DisplayName = option.DisplayName,
        Description = option.Description,
        ItemDescription = option.ItemDescription,
        WeaponId = option.WeaponId,
        CardConfigEntity = option.CardConfigEntity,
        WeaponBaseDescription = option.WeaponBaseDescription,
        WeaponUpgradeDescription = option.WeaponUpgradeDescription,
    };

    private bool TryGetPlayer(out Entity player)
    {
        player = Entity.Null;
        if (world == null || !world.IsCreated)
        {
            world = World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated) return false;
            playerQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<PlayerTag>());
            queryCreated = true;
        }
        return playerQuery.TryGetSingletonEntity<PlayerTag>(out player);
    }

    private void OnDestroy()
    {
        if (viewModel != null)
        {
            viewModel.BuyRequested -= RequestBuy;
            viewModel.LockToggleRequested -= ToggleLock;
            viewModel.RefreshRequested -= RequestRefresh;
            viewModel.ContinueRequested -= RequestContinue;
        }
        view?.Unbind();
        viewModel?.Dispose();
        if (queryCreated && world != null && world.IsCreated) playerQuery.Dispose();
        queryCreated = false;
    }
}
