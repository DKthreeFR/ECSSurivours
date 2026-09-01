using System;
using System.Collections.Generic;
using UnityEngine;

// 商店单卡的 UI 数据。Sprite 只存在于展示层，不写入普通 ECS 运行时组件。
public sealed class ShopCardViewModel
{
    public string CardId { get; }
    public string DisplayName { get; }
    public string Description { get; }
    public string EffectDescription { get; }
    public Sprite Icon { get; }
    public int Price { get; }
    public bool IsWeapon { get; }
    public bool IsLocked { get; }
    public bool CanBuy { get; }
    public bool CanInteract { get; }

    public ShopCardViewModel(
        string cardId,
        string displayName,
        string description,
        string effectDescription,
        Sprite icon,
        int price,
        bool isWeapon,
        bool isLocked,
        bool canBuy,
        bool canInteract = true)
    {
        CardId = cardId ?? string.Empty;
        DisplayName = displayName ?? string.Empty;
        Description = description ?? string.Empty;
        EffectDescription = effectDescription ?? string.Empty;
        Icon = icon;
        Price = Mathf.Max(0, price);
        IsWeapon = isWeapon;
        IsLocked = isLocked;
        CanBuy = canBuy;
        CanInteract = canInteract;
    }
}

// 商店面板的显示状态与用户命令。
public sealed class UpgradeShopPanelViewModel : UiViewModelBase
{
    private IReadOnlyList<ShopCardViewModel> options = Array.Empty<ShopCardViewModel>();
    private IReadOnlyList<Sprite> weaponIcons = Array.Empty<Sprite>();
    private IReadOnlyList<Sprite> itemIcons = Array.Empty<Sprite>();

    public IReadOnlyList<ShopCardViewModel> Options => options;
    public IReadOnlyList<Sprite> WeaponIcons => weaponIcons;
    public IReadOnlyList<Sprite> ItemIcons => itemIcons;
    public int Gold { get; private set; }
    public int RefreshCost { get; private set; }
    /// <summary>服务端确认后仍显示面板，但禁止购买、刷新、锁定和再次确认。</summary>
    public bool CanInteract { get; private set; }
    public bool CanRefresh => IsVisible && Gold >= RefreshCost;

    public event Action<int> BuyRequested;
    public event Action<int> LockToggleRequested;
    public event Action RefreshRequested;
    public event Action ContinueRequested;

    public void SetState(
        IReadOnlyList<ShopCardViewModel> newOptions,
        IReadOnlyList<Sprite> newWeaponIcons,
        IReadOnlyList<Sprite> newItemIcons,
        int gold,
        int refreshCost,
        bool visible,
        bool canInteract = true)
    {
        options = newOptions ?? Array.Empty<ShopCardViewModel>();
        weaponIcons = newWeaponIcons ?? Array.Empty<Sprite>();
        itemIcons = newItemIcons ?? Array.Empty<Sprite>();
        Gold = Mathf.Max(0, gold);
        RefreshCost = Mathf.Max(1, refreshCost);
        CanInteract = canInteract;

        if (visible) Show(); else Hide();
        NotifyPropertyChanged(string.Empty);
    }

    public void RequestBuy(int index)
    {
        if (IsVisible && CanInteract && index >= 0 && index < options.Count && options[index].CanBuy)
        {
            BuyRequested?.Invoke(index);
        }
    }

    public void RequestLockToggle(int index)
    {
        if (IsVisible && CanInteract && index >= 0 && index < options.Count)
        {
            LockToggleRequested?.Invoke(index);
        }
    }

    public void RequestRefresh()
    {
        if (CanRefresh && CanInteract) RefreshRequested?.Invoke();
    }

    public void RequestContinue()
    {
        if (IsVisible && CanInteract) ContinueRequested?.Invoke();
    }

    public override void Dispose()
    {
        BuyRequested = null;
        LockToggleRequested = null;
        RefreshRequested = null;
        ContinueRequested = null;
        base.Dispose();
    }
}
