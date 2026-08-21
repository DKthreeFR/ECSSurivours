using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 属性卡预制体的单卡 View。
// 卡牌只负责显示名称、描述并把点击索引交给面板 View。
public sealed class UpgradeAttrCardView : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private TMP_Text cardNameText;
    [SerializeField] private TMP_Text cardEffectText;
    [SerializeField] private Image cardIcon;

    private int optionIndex;
    private Action<int> clickHandler;

    public void Initialize(int index, Sprite icon, string cardName, string cardDescription, Action<int> onClick)
    {
        cardNameText ??= FindText("CardName");
        cardEffectText ??= FindText("CardEffectText");
        cardIcon ??= FindImage("CardIcon");

        optionIndex = index;
        clickHandler = onClick;
        if (cardNameText != null)
        {
            cardNameText.text = cardName ?? string.Empty;
        }

        if (cardEffectText != null)
        {
            cardEffectText.text = cardDescription ?? string.Empty;
        }

        if (cardIcon != null)
        {
            cardIcon.sprite = icon;
            cardIcon.enabled = icon != null;
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        clickHandler?.Invoke(optionIndex);
    }

    private TMP_Text FindText(string objectName)
    {
        foreach (var text in GetComponentsInChildren<TMP_Text>(true))
        {
            if (text.name == objectName)
            {
                return text;
            }
        }

        return null;
    }

    private Image FindImage(string objectName)
    {
        foreach (var image in GetComponentsInChildren<Image>(true))
        {
            if (image.name == objectName)
            {
                return image;
            }
        }

        return null;
    }
}
