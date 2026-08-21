using TMPro;
using UnityEngine;

// 显示玩家四项当前属性。场景中两个 PlayerAttrView 都复用此 View。
public sealed class PlayerAttributePanelView : UiViewBase<PlayerAttributeViewModel>
{
    private TMP_Text moveSpeedText;
    private TMP_Text pickupRangeText;
    private TMP_Text pickupSpeedText;
    private TMP_Text maxHealthText;

    private void Awake()
    {
        CacheReferences();
        if (ViewModel != null) RefreshView();
    }

    protected override void OnBind(PlayerAttributeViewModel viewModel)
    {
        CacheReferences();
    }

    protected override void RefreshView()
    {
        if (ViewModel == null) return;
        SetText(moveSpeedText, ViewModel.MoveSpeed);
        SetText(pickupRangeText, ViewModel.PickupRange);
        SetText(pickupSpeedText, ViewModel.PickupSpeed);
        SetText(maxHealthText, ViewModel.MaxHealth);
    }

    private void CacheReferences()
    {
        moveSpeedText ??= FindText("PlayerMoveSpeedValue");
        pickupRangeText ??= FindText("PlayerPickUpRangeValue");
        pickupSpeedText ??= FindText("PlayerPickUpSpeedValue");
        maxHealthText ??= FindText("MaxHpAttrValue");
    }

    private TMP_Text FindText(string objectName)
    {
        foreach (var text in GetComponentsInChildren<TMP_Text>(true))
            if (text.name == objectName) return text;
        return null;
    }

    private static void SetText(TMP_Text text, float value)
    {
        if (text != null) text.text = value.ToString("0.##");
    }
}
