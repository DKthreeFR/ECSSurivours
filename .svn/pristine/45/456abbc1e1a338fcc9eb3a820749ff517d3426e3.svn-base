using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>一个可点击的角色选项。</summary>
public sealed class CharacterSelectSlot : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private Image selectIcon;
    [SerializeField] private TMP_Text selectName;
    [SerializeField] private GameObject beSelected;
    private Action<CharacterSelectSlot> onSelected;
    private string characterId;

    /// <summary>绑定角色数据并刷新图标、名称。</summary>
    public void Setup(PlayerAuthoring player, Action<CharacterSelectSlot> callback)
    {
        onSelected = callback;
        characterId = player != null ? player.CharacterId : string.Empty;
        selectIcon ??= transform.Find("SelectIcon")?.GetComponent<Image>();
        selectName ??= transform.Find("SelectName")?.GetComponent<TMP_Text>();
        beSelected ??= transform.Find("BeSelected")?.gameObject;
        if (selectIcon != null) selectIcon.sprite = player != null ? player.PlayerIcon : null;
        if (selectName != null) selectName.text = player != null ? player.PlayerName : string.Empty;
        SetSelected(false);
    }

    /// <summary>返回角色稳定 ID，联机提交时使用它而不是列表下标。</summary>
    public string GetCharacterId() => characterId;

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
