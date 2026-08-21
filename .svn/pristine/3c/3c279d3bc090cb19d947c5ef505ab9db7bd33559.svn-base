using System.Collections.Generic;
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
        RefreshFromEcs();
    }

    public void ShowFromEcs()
    {
        RefreshFromEcs();
    }

    public void HidePanel()
    {
        viewModel?.SetState(null, null, null, 0, 1, false);
    }

    private void RequestBuy(int index)
    {
        if (TryGetPlayer(out var player))
            PlayerShopCommands.RequestPurchase(player, index, world.EntityManager);
    }

    private void ToggleLock(int index)
    {
        if (TryGetPlayer(out var player))
            PlayerShopCommands.ToggleLock(player, index, world.EntityManager);
    }

    private void RequestRefresh()
    {
        if (TryGetPlayer(out var player))
            PlayerShopCommands.RequestRefresh(player, world.EntityManager);
    }

    private void RequestContinue()
    {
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

        var weaponIcons = new List<Sprite>();
        var itemIcons = new List<Sprite>();
        var owned = entityManager.GetBuffer<PlayerOwnedCard>(player);
        for (var index = 0; index < owned.Length; index++)
        {
            var icon = GetIcon(owned[index].CardConfigEntity, entityManager);
            if (owned[index].EffectType == UpgradeCardEffectType.Weapon) weaponIcons.Add(icon);
            else if (owned[index].EffectType == UpgradeCardEffectType.Item) itemIcons.Add(icon);
        }

        viewModel.SetState(cards, weaponIcons, itemIcons, gold.Value,
            refreshState.CurrentCost, shopState.IsOpen);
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
