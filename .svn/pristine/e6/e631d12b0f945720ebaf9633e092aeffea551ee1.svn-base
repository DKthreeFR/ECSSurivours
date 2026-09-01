using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 武器卡和道具卡共用的单卡 View。
// 两套预制体节点名称保持一致，因此可以由同一脚本绑定购买、锁定和图标逻辑。
public sealed class UpgradeShopCardView : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI cardNameText;
    [SerializeField] private TextMeshProUGUI cardDescriptionText;
    [SerializeField] private TextMeshProUGUI cardEffectText;
    [SerializeField] private TextMeshProUGUI buyText;
    [SerializeField] private Image cardIcon;
    [SerializeField] private Button buyButton;
    [SerializeField] private Button lockButton;
    [SerializeField] private string buyTextTemplate = "购买-{cost}";

    public void Initialize(
        int index,
        ShopCardViewModel card,
        Action<int> onBuy,
        Action<int> onLockToggle)
    {
        cardNameText ??= FindText("CardName");
        cardDescriptionText ??= FindText("CardDescriptionText");
        cardEffectText ??= FindText("CardEffectText");
        cardIcon ??= FindImage("CardIcon");
        buyButton ??= FindButton("BtnBuy");
        lockButton ??= FindButton("BtnLock");
        buyText ??= FindTextInButton(buyButton);

        if (buyText != null && buyText.text.Contains("{cost}"))
        {
            buyTextTemplate = buyText.text;
        }

        if (cardNameText != null) cardNameText.text = card.DisplayName;
        if (cardDescriptionText != null) cardDescriptionText.text = card.Description;
        if (cardEffectText != null) cardEffectText.text = card.EffectDescription;
        if (cardIcon != null)
        {
            cardIcon.sprite = card.Icon;
            cardIcon.enabled = card.Icon != null;
        }

        if (buyText != null) buyText.text = buyTextTemplate.Replace("{cost}", card.Price.ToString());
        if (buyButton != null)
        {
            buyButton.onClick.RemoveAllListeners();
            buyButton.interactable = card.CanBuy;
            buyButton.onClick.AddListener(() => onBuy?.Invoke(index));
        }

        if (lockButton != null)
        {
            lockButton.onClick.RemoveAllListeners();
            lockButton.interactable = card.CanInteract;
            lockButton.onClick.AddListener(() => onLockToggle?.Invoke(index));
            var lockText = FindTextInButton(lockButton);
            if (lockText != null) lockText.text = card.IsLocked ? "已锁定" : "锁定";
        }
    }

    private TextMeshProUGUI FindText(string objectName)
    {
        foreach (var text in GetComponentsInChildren<TextMeshProUGUI>(true))
            if (text.name == objectName) return text;
        return null;
    }

    private Image FindImage(string objectName)
    {
        foreach (var image in GetComponentsInChildren<Image>(true))
            if (image.name == objectName) return image;
        return null;
    }

    private Button FindButton(string objectName)
    {
        foreach (var button in GetComponentsInChildren<Button>(true))
            if (button.name == objectName) return button;
        return null;
    }

    private static TextMeshProUGUI FindTextInButton(Button button)
    {
        return button == null ? null : button.GetComponentInChildren<TextMeshProUGUI>(true);
    }
}
