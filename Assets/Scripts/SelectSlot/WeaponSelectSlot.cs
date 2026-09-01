using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>一个可点击的武器选项。</summary>
public sealed class WeaponSelectSlot : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private Image selectIcon;
    [SerializeField] private TMP_Text selectName;
    [SerializeField] private GameObject beSelected;
    private Action<WeaponSelectSlot> onSelected;
    private string weaponId;

    /// <summary>绑定武器卡，并缓存它的稳定武器 ID。</summary>
    public void Setup(UpgradeCardDefinition card, Action<WeaponSelectSlot> callback)
    {
        onSelected = callback;
        weaponId = card?.WeaponDefinition != null ? card.WeaponDefinition.WeaponId : string.Empty;
        selectIcon ??= transform.Find("SelectIcon")?.GetComponent<Image>();
        selectName ??= transform.Find("SelectName")?.GetComponent<TMP_Text>();
        beSelected ??= transform.Find("BeSelected")?.gameObject;
        if (selectIcon != null) selectIcon.sprite = card != null ? card.Icon : null;
        if (selectName != null) selectName.text = card != null ? card.DisplayName : string.Empty;
        SetSelected(false);
    }

    /// <summary>返回该选项对应的武器 ID。</summary>
    public string GetWeaponId() => weaponId;

    /// <summary>设置选中框显示状态。</summary>
    public void SetSelected(bool selected)
    {
        if (beSelected != null) beSelected.SetActive(selected);
    }

    /// <summary>把 UI 点击转交给选择面板。</summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        onSelected?.Invoke(this);
    }
}
