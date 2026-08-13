using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

// 单张升级卡牌的显示和点击处理
public class UpgradeCardView : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private TextMeshProUGUI cardNameText;
    [SerializeField] private TextMeshProUGUI descriptionText;

    private int optionIndex;
    private Action<int> clickHandler;

    public void Initialize(int index, string cardName, string description, Action<int> onClick)
    {
        if (cardNameText == null)
        {
            cardNameText = FindText("CardName");
        }

        if (descriptionText == null)
        {
            descriptionText = FindText("CardDescrption");
        }

        optionIndex = index;
        clickHandler = onClick;
        if (cardNameText != null)
        {
            cardNameText.text = cardName;
        }

        if (descriptionText != null)
        {
            descriptionText.text = description;
        }
    }

    //点击接口 
    public void OnPointerClick(PointerEventData eventData)
    {
      //把卡牌索引传出去
        clickHandler?.Invoke(optionIndex);
    }

    private TextMeshProUGUI FindText(string objectName)
    {
        foreach (var text in GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (text.name == objectName)
            {
                return text;
            }
        }

        return null;
    }
}
