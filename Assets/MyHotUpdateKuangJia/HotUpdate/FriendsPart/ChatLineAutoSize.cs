#if FANTASY_UNITY
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 聊天气泡的自适应布局。
/// 短文本按首选宽度收缩，长文本达到最大宽度后自动换行并增加气泡高度。
/// </summary>
[DisallowMultipleComponent]
public sealed class ChatLineAutoSize : MonoBehaviour
{
    [Header("消息对象")]
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private RectTransform bubble;
    [SerializeField] private RectTransform lineRect;

    [Header("气泡尺寸")]
    [SerializeField] private float minBubbleWidth = 110f;
    [SerializeField] private float maxBubbleWidth = 500f;
    [SerializeField] private float minBubbleHeight = 50f;
    [SerializeField] private float horizontalPadding = 90f;
    [SerializeField] private float verticalPadding = 24f;
    [SerializeField] private bool keepBubbleTop = true;

    [Header("消息行尺寸")]
    [SerializeField] private float minLineHeight = 100f;
    [SerializeField] private float lineExtraHeight = 50f;
    [SerializeField] private float maxMessageHeight = 0f;

    private LayoutElement layoutElement;
    private float bubbleTop;
    private bool bubbleTopInitialized;
    private Coroutine delayedRefresh;

    private void Awake()
    {
        ResolveReferences();
        EnsureLayoutElement();
        CacheBubbleTop();
    }

    private void OnEnable()
    {
        // 预制体默认文本可能在实例化时已经存在，启用时先做一次初始布局。
        if (messageText != null)
        {
            RefreshLayout();
            ScheduleRefresh();
        }
    }

    /// <summary>写入消息并在当前帧及下一帧各刷新一次布局。</summary>
    public void SetMessage(string value)
    {
        ResolveReferences();
        if (messageText == null) return;

        messageText.text = value ?? string.Empty;
        RefreshLayout();
        ScheduleRefresh();
    }

    /// <summary>
    /// 在外部写入 PlayerChatText 后调用，重新计算气泡和整行高度。
    /// </summary>
    public void RefreshLayout()
    {
        ResolveReferences();
        EnsureLayoutElement();
        if (messageText == null || bubble == null || lineRect == null) return;

        var value = messageText.text ?? string.Empty;
        // 先测量不换行的自然宽度，让短文本的气泡尽量紧凑。
        messageText.enableWordWrapping = false;
        messageText.overflowMode = TextOverflowModes.Overflow;
        messageText.ForceMeshUpdate(true, true);
        var naturalWidth = messageText.GetPreferredValues(value, 100000f, 100000f).x;
        if (float.IsNaN(naturalWidth) || float.IsInfinity(naturalWidth)) naturalWidth = minBubbleWidth;
        var bubbleWidth = Mathf.Clamp(
            naturalWidth + horizontalPadding,
            minBubbleWidth,
            Mathf.Max(minBubbleWidth, maxBubbleWidth));

        // 到达最大宽度后，文本区域固定宽度并允许换行。
        messageText.enableWordWrapping = true;
        messageText.overflowMode = TextOverflowModes.Overflow;
        var textWidth = Mathf.Max(1f, bubbleWidth - horizontalPadding);
        SetWidth(messageText.rectTransform, textWidth);

        // 临时给文本一个足够高的区域，读取 TMP 实际生成的多行渲染高度。
        SetHeight(messageText.rectTransform, 100000f);
        messageText.ForceMeshUpdate(true, true);
        var preferredHeight = messageText.GetRenderedValues(false).y;
        if (preferredHeight <= 0f)
        {
            preferredHeight = messageText.GetPreferredValues(value, textWidth, 100000f).y;
        }
        if (float.IsNaN(preferredHeight) || float.IsInfinity(preferredHeight)) preferredHeight = minBubbleHeight;
        if (maxMessageHeight > 0f)
        {
            preferredHeight = Mathf.Min(preferredHeight, maxMessageHeight);
        }

        var bubbleHeight = Mathf.Max(minBubbleHeight, preferredHeight + verticalPadding);
        SetSize(bubble, bubbleWidth, bubbleHeight);
        if (keepBubbleTop && bubbleTopInitialized)
        {
            // 预制体的用户名在气泡上方，保持气泡顶部不动，新增高度向下扩展。
            var topOffset = 1f - bubble.pivot.y;
            var position = bubble.anchoredPosition;
            position.y = bubbleTop - bubbleHeight * topOffset;
            bubble.anchoredPosition = position;
        }
        SetHeight(messageText.rectTransform, preferredHeight);

        // 当前预制体的用户名位于气泡上方，额外保留 50 像素避免上下重叠。
        var lineHeight = Mathf.Max(minLineHeight, bubbleHeight + lineExtraHeight);
        SetHeight(lineRect, lineHeight);
        if (layoutElement != null)
        {
            layoutElement.minHeight = lineHeight;
            layoutElement.preferredHeight = lineHeight;
            layoutElement.flexibleHeight = 0f;
        }

        // 保持最终状态：达到最大宽度后必须允许换行。
        messageText.enableWordWrapping = true;
        messageText.overflowMode = TextOverflowModes.Overflow;

        LayoutRebuilder.MarkLayoutForRebuild(lineRect);
        var content = lineRect.parent as RectTransform;
        if (content != null) LayoutRebuilder.MarkLayoutForRebuild(content);
    }

    private void ScheduleRefresh()
    {
        if (!isActiveAndEnabled) return;
        if (delayedRefresh != null) StopCoroutine(delayedRefresh);
        delayedRefresh = StartCoroutine(RefreshOnNextFrame());
    }

    private IEnumerator RefreshOnNextFrame()
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        RefreshLayout();
        if (lineRect != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(lineRect);
            if (lineRect.parent is RectTransform content)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            }
        }
        delayedRefresh = null;
    }

    private void ResolveReferences()
    {
        lineRect ??= GetComponent<RectTransform>();
        messageText ??= FindText("PlayerChatText");
        bubble ??= FindTransform("PlayerChat") as RectTransform;
    }

    private void EnsureLayoutElement()
    {
        layoutElement ??= GetComponent<LayoutElement>();
        if (layoutElement == null) layoutElement = gameObject.AddComponent<LayoutElement>();
    }

    private void CacheBubbleTop()
    {
        if (bubble == null || bubbleTopInitialized) return;
        bubbleTop = bubble.anchoredPosition.y + bubble.rect.height * (1f - bubble.pivot.y);
        bubbleTopInitialized = true;
    }

    private TMP_Text FindText(string objectName)
    {
        foreach (var child in GetComponentsInChildren<Transform>(true))
        {
            if (child.name == objectName && child.TryGetComponent<TMP_Text>(out var text))
            {
                return text;
            }
        }

        return null;
    }

    private Transform FindTransform(string objectName)
    {
        foreach (var child in GetComponentsInChildren<Transform>(true))
        {
            if (child.name == objectName) return child;
        }

        return null;
    }

    private static void SetWidth(RectTransform rect, float width)
    {
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
    }

    private static void SetHeight(RectTransform rect, float height)
    {
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
    }

    private static void SetSize(RectTransform rect, float width, float height)
    {
        SetWidth(rect, width);
        SetHeight(rect, height);
    }
}
#endif
