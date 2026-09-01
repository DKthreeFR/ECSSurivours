using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 商店场景 View：负责生成武器/道具卡、更新金币、购买栏位和按钮视觉。
public sealed class UpgradeShopPanelView : UiViewBase<UpgradeShopPanelViewModel>
{
    [SerializeField] private Transform cardContainer;
    [SerializeField] private Transform itemContainer;
    [SerializeField] private Transform weaponContainer;
    [SerializeField] private TextMeshProUGUI moneyText;
    [SerializeField] private Button refreshButton;
    [SerializeField] private Button goNextButton;
    [SerializeField] private TextMeshProUGUI refreshText;
    // 预制体由 UIManager 统一持有，通过 Configure 在运行时注入。
    private GameObject weaponCardPrefab;
    private GameObject itemCardPrefab;
    private GameObject singleSlotPrefab;
    [SerializeField] private string refreshTextTemplate = "{cost}";
    private string renderedCardSignature;
    private string renderedInventorySignature;

    public void Configure(
        GameObject weaponPrefab,
        GameObject itemPrefab,
        GameObject slotPrefab)
    {
        weaponCardPrefab = weaponPrefab;
        itemCardPrefab = itemPrefab;
        singleSlotPrefab = slotPrefab;

        // 面板首次从 YooAsset 创建时，Bridge 可能已经用空预制体刷新过一次。
        // 那次刷新不会生成卡牌，但会写入渲染签名；这里必须主动清空签名，
        // 保证资源注入完成后，即使 ECS 卡牌数据没有变化也会重新创建卡牌。
        renderedCardSignature = null;
        renderedInventorySignature = null;
        if (ViewModel != null)
        {
            RefreshView();
        }
    }

    private void Awake()
    {
        CacheReferences();
        if (refreshText != null && refreshText.text.Contains("{cost}"))
            refreshTextTemplate = refreshText.text;
        if (ViewModel != null) RefreshView();
    }

    protected override void OnBind(UpgradeShopPanelViewModel viewModel)
    {
        CacheReferences();
        refreshButton?.onClick.AddListener(viewModel.RequestRefresh);
        goNextButton?.onClick.AddListener(viewModel.RequestContinue);
    }

    protected override void OnUnbind(UpgradeShopPanelViewModel viewModel)
    {
        refreshButton?.onClick.RemoveListener(viewModel.RequestRefresh);
        goNextButton?.onClick.RemoveListener(viewModel.RequestContinue);
    }

    protected override void RefreshView()
    {
        if (ViewModel == null) return;

        if (moneyText != null) moneyText.text = $"金币：{ViewModel.Gold}";
        if (refreshText != null) refreshText.text = refreshTextTemplate.Replace("{cost}", ViewModel.RefreshCost.ToString());
        if (refreshButton != null) refreshButton.interactable = ViewModel.CanInteract && ViewModel.CanRefresh;
        if (goNextButton != null) goNextButton.interactable = ViewModel.CanInteract;

        var cardSignature = BuildCardSignature(ViewModel.Options);
        if (cardSignature != renderedCardSignature)
        {
            renderedCardSignature = cardSignature;
            RenderCards();
        }

        var inventorySignature = BuildInventorySignature(ViewModel.WeaponIcons, ViewModel.ItemIcons);
        if (inventorySignature != renderedInventorySignature)
        {
            renderedInventorySignature = inventorySignature;
            RenderSlots(weaponContainer, ViewModel.WeaponIcons);
            RenderSlots(itemContainer, ViewModel.ItemIcons);
        }
    }

    private void RenderCards()
    {
        ClearChildren(cardContainer);
        if (cardContainer == null) return;

        for (var index = 0; index < ViewModel.Options.Count; index++)
        {
            var option = ViewModel.Options[index];
            var prefab = option.IsWeapon ? weaponCardPrefab : itemCardPrefab;
            if (prefab == null) continue;
            var cardObject = InstantiateAsGameObject(prefab, cardContainer);
            if (cardObject == null) continue;
            var card = cardObject.GetComponent<UpgradeShopCardView>() ??
                cardObject.AddComponent<UpgradeShopCardView>();
            card.Initialize(index, option, ViewModel.RequestBuy, ViewModel.RequestLockToggle);
        }
    }

    private void RenderSlots(Transform container, IReadOnlyList<Sprite> icons)
    {
        ClearChildren(container);
        if (container == null || singleSlotPrefab == null) return;

        for (var index = 0; index < icons.Count; index++)
        {
            var slot = InstantiateAsGameObject(singleSlotPrefab, container);
            if (slot == null) continue;
            foreach (var image in slot.GetComponentsInChildren<Image>(true))
            {
                if (image.name == "SlotItem")
                {
                    image.sprite = icons[index];
                    image.enabled = icons[index] != null;
                    break;
                }
            }
        }
    }

    private void CacheReferences()
    {
        cardContainer ??= FindChild<Transform>("CardContainer");
        moneyText ??= FindChild<TextMeshProUGUI>("MoneyText");
        refreshButton ??= FindChild<Button>("ButtonRefresh");
        goNextButton ??= FindChild<Button>("ButtonGoNext");
        refreshText ??= refreshButton == null ? null : refreshButton.GetComponentInChildren<TextMeshProUGUI>(true);

        foreach (var transform in GetComponentsInChildren<Transform>(true))
        {
            if (transform.name != "ItemContainer") continue;
            if (transform.parent != null && transform.parent.name == "PlayerWeapon") weaponContainer ??= transform;
            if (transform.parent != null && transform.parent.name == "PlayerItem") itemContainer ??= transform;
        }
    }

    private T FindChild<T>(string objectName) where T : Component
    {
        foreach (var component in GetComponentsInChildren<T>(true))
            if (component.name == objectName) return component;
        return null;
    }

    private static void ClearChildren(Transform container)
    {
        if (container == null) return;
        for (var index = container.childCount - 1; index >= 0; index--)
            Destroy(container.GetChild(index).gameObject);
    }

    // 通过预制体的 Transform 实例化，避免当前 Unity 版本对 Object/ GameObject
    // 重载返回基础 UnityEngine.Object 后无法转换回 GameObject 的问题。
    private static GameObject InstantiateAsGameObject(
        GameObject prefab,
        Transform parent)
    {
        if (prefab == null || parent == null) return null;

        var sourceTransform = prefab.transform;
        if (sourceTransform == null)
        {
            Debug.LogError($"商店 UI 预制体 {prefab.name} 缺少 Transform，无法实例化。", prefab);
            return null;
        }

        var instanceTransform = UnityEngine.Object.Instantiate(
            sourceTransform,
            parent,
            false);
        return instanceTransform == null ? null : instanceTransform.gameObject;
    }

    private static string BuildCardSignature(IReadOnlyList<ShopCardViewModel> cards)
    {
        var signature = string.Empty;
        for (var index = 0; index < cards.Count; index++)
        {
            var card = cards[index];
            signature += $"{card.CardId}:{card.Price}:{card.CanBuy}:{card.CanInteract}:{card.IsLocked}:{card.EffectDescription}|";
        }
        return signature;
    }

    private static string BuildInventorySignature(IReadOnlyList<Sprite> weapons, IReadOnlyList<Sprite> items)
    {
        var signature = "W";
        for (var index = 0; index < weapons.Count; index++) signature += weapons[index] == null ? "0," : weapons[index].GetInstanceID() + ",";
        signature += "I";
        for (var index = 0; index < items.Count; index++) signature += items[index] == null ? "0," : items[index].GetInstanceID() + ",";
        return signature;
    }
}
