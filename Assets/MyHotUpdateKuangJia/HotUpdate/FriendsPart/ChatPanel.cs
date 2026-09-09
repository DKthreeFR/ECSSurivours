#if FANTASY_UNITY
using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>好友私聊窗口，根据发送者选择 Mine/Other 聊天气泡预制体。</summary>
public sealed class ChatPanel : MonoBehaviour
{
    // 聊天气泡的父节点、输入框、发送按钮和当前聊天对象。
    [SerializeField] private Transform content;
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private TMP_InputField input;
    [SerializeField] private Button sendButton;
    [SerializeField] private Button closeButton;
    // Content 底部的安全间距，避免最后一条消息贴住 Viewport 边缘。
    [SerializeField] private float bottomContentPadding = 96f;
    private long targetAccountId;
    private int rebuildVersion;
    private bool sending;

    private void Awake()
    {
        // 兼容预制体字段未序列化或节点被替换的情况，运行时按名称补齐引用。
        content ??= Find("ChatScrollView/Viewport/Content") ?? Find("ChatScrollView/Content");
        scrollRect ??= Find("ChatScrollView")?.GetComponent<ScrollRect>();
        input ??= Find("ChatInputFiled")?.GetComponent<TMP_InputField>();
        sendButton ??= Find("ChatSendButton")?.GetComponent<Button>();
        closeButton ??= Find("CloseButton")?.GetComponent<Button>();
        EnsureContentPadding();
        if (scrollRect != null && content is RectTransform contentRect)
        {
            // 确保 ScrollRect 使用当前预制体中的 Content，而不是旧的序列化引用。
            scrollRect.content = contentRect;
        }
        // 找到预制体控件并监听网络层的聊天消息事件。
        sendButton?.onClick.AddListener(SendAsync);
        closeButton?.onClick.AddListener(CloseChatPanel);
        var service = FriendsRuntime.Service;
        if (service != null) service.ChatReceived += OnChatReceived;
    }

    private void CloseChatPanel()
    {
        FriendsRuntime.Ui?.HidePanel(FriendsUiPanel.Chat);
    }

    private void OnEnable()
    {
        if (targetAccountId > 0) FriendChatUnreadStore.SetActiveConversation(targetAccountId);
        var service = FriendsRuntime.Service;
        if (service != null)
        {
            service.ChatReceived -= OnChatReceived;
            service.ChatReceived += OnChatReceived;
        }

        RebuildAsync();
    }

    private void OnDestroy()
    {
        FriendChatUnreadStore.ClearActiveConversation();
        var service = FriendsRuntime.Service;
        if (service != null) service.ChatReceived -= OnChatReceived;
        sendButton?.onClick.RemoveListener(SendAsync);
        closeButton?.onClick.RemoveListener(CloseChatPanel);
    }

    private void OnDisable()
    {
        // 关闭聊天窗口后不再把该会话视为当前查看对象，后续消息应重新累计红点。
        FriendChatUnreadStore.ClearActiveConversation();
    }

    public void SetTarget(long accountId)
    {
        // 好友条目打开聊天时设置目标账号，然后重建对应会话记录。
        targetAccountId = accountId;
        FriendChatUnreadStore.SetActiveConversation(accountId);
        RebuildAsync();
    }

    private void OnChatReceived()
    {
        // 当前正在查看的会话视为已读；其它好友的消息仍由未读仓库累计。
        if (targetAccountId > 0) FriendChatUnreadStore.SetActiveConversation(targetAccountId);
        RebuildAsync();
    }

    private async void SendAsync()
    {
        // 客户端只提交目标账号和文本，好友关系、长度和在线状态由服务端验证。
        var service = FriendsRuntime.Service;
        if (service == null || !service.IsLoggedIn || !service.IsConnected)
        {
            FriendsRuntime.Ui?.ShowTip("当前未登录或网络连接已断开。");
            return;
        }

        if (targetAccountId == 0)
        {
            FriendsRuntime.Ui?.ShowTip("请先选择聊天对象。");
            return;
        }

        if (input == null || string.IsNullOrWhiteSpace(input.text)) return;
        if (sending) return;

        sending = true;
        if (sendButton != null) sendButton.interactable = false;
        var contentText = input.text.Trim();
        try
        {
            var result = await service.SendChatAsync(targetAccountId, contentText);
            if (!result.Succeeded)
            {
                FriendsRuntime.Ui?.ShowTip($"发送失败：{result.ErrorCode}");
                return;
            }

            input.text = string.Empty;
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[ChatPanel] 发送聊天异常: {exception.Message}", this);
            FriendsRuntime.Ui?.ShowTip("发送失败：网络连接异常。");
        }
        finally
        {
            sending = false;
            if (sendButton != null) sendButton.interactable = true;
        }
    }

    private async void RebuildAsync()
    {
        // 从网络管理器的聊天快照重建 UI，不直接保存 Fantasy 消息对象。
        var service = FriendsRuntime.Service;
        if (content == null || service == null || FriendsRuntime.Ui == null) return;
        var version = ++rebuildVersion;
        var selectedTarget = targetAccountId;
        // 刷新前删除旧气泡，确保不会重复显示。
        for (var i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
        foreach (var message in service.Chats)
        {
            if (selectedTarget != 0 && message.FromAccountId != selectedTarget && message.ToAccountId != selectedTarget) continue;
            // 根据发送者账号决定使用我方气泡还是对方气泡。
            var address = message.FromAccountId == service.AccountId ? "MineChatLine" : "OtherChatLine";
            var prefab = await FriendsRuntime.Ui.GetAssetAsync(address);
            if (version != rebuildVersion || selectedTarget != targetAccountId || !isActiveAndEnabled) return;
            if (prefab == null) continue;
            var instance = Instantiate(prefab, content, false);
            SetText(instance, "PlayerUsername", message.FromUserName);

            // 文本写入后重新测量气泡，让短消息收缩、长消息换行增高。
            var autoSize = instance.GetComponent<ChatLineAutoSize>() ?? instance.AddComponent<ChatLineAutoSize>();
            autoSize.SetMessage(message.Content);
        }

        // 添加无图形的底部占位项，确保最后一条超长消息有额外的滚动空间。
        AddBottomSpacer();

        Canvas.ForceUpdateCanvases();
        if (content is RectTransform contentRect)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
        }

        StartCoroutine(ScrollToBottomAfterLayout());

        Debug.Log($"[ChatPanel] 重建聊天记录: Target={selectedTarget}, Count={content.childCount}", this);
    }

    /// <summary>
    /// 等待 TMP 和 ContentSizeFitter 完成最后一轮布局后，再定位到聊天底部。
    /// </summary>
    private IEnumerator ScrollToBottomAfterLayout()
    {
        // 每条气泡可能会在下一帧完成 TMP 测量，因此等待两轮布局更新。
        yield return null;
        Canvas.ForceUpdateCanvases();
        if (content is RectTransform contentRect)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
        }

        yield return null;
        Canvas.ForceUpdateCanvases();
        if (content is RectTransform rebuiltContentRect)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(rebuiltContentRect);
        }

        // 等待本帧 UI 渲染前的最后一次布局回调，处理超长文本的最终高度。
        yield return new WaitForEndOfFrame();
        Canvas.ForceUpdateCanvases();
        if (content is RectTransform finalContentRect)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(finalContentRect);
            EnsureContentHeight(finalContentRect);
        }

        if (scrollRect != null)
        {
            scrollRect.StopMovement();
            scrollRect.verticalNormalizedPosition = 0f;
            SnapScrollContentToBottom();
        }
    }

    /// <summary>
    /// 按实际尺寸把 Content 移到最底部。
    /// 动态文本高度变化时，单独设置 normalizedPosition 可能仍停在旧的底部位置。
    /// </summary>
    private void SnapScrollContentToBottom()
    {
        if (scrollRect == null || scrollRect.content == null) return;

        var contentRect = scrollRect.content;
        var viewportRect = scrollRect.viewport;
        if (viewportRect == null) viewportRect = scrollRect.GetComponent<RectTransform>();
        if (viewportRect == null) return;

        var hiddenHeight = Mathf.Max(0f, contentRect.rect.height - viewportRect.rect.height);
        var anchoredPosition = contentRect.anchoredPosition;
        anchoredPosition.y = hiddenHeight;
        contentRect.anchoredPosition = anchoredPosition;
    }

    /// <summary>
    /// 根据每个聊天行的首选高度重新计算 Content 高度。
    /// 这一步避免 ContentSizeFitter 仍使用 TMP 更新前的旧高度，导致底部内容无法滚出。
    /// </summary>
    private void EnsureContentHeight(RectTransform contentRect)
    {
        var layout = contentRect.GetComponent<VerticalLayoutGroup>();
        if (layout == null) return;

        var childCount = contentRect.childCount;
        // Padding 是整数，但间距和聊天行高度是浮点数，统一用 float 计算。
        float totalHeight = layout.padding.top + layout.padding.bottom;
        if (childCount > 1) totalHeight += layout.spacing * (childCount - 1);

        for (var i = 0; i < childCount; i++)
        {
            if (!(contentRect.GetChild(i) is RectTransform childRect)) continue;

            var childHeight = LayoutUtility.GetPreferredHeight(childRect);
            if (childHeight <= 0f) childHeight = childRect.rect.height;
            totalHeight += Mathf.Max(0f, childHeight);
        }

        contentRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, totalHeight);
    }

    /// <summary>
    /// 给 Content 强制保留底部空白，即使旧版 YooAsset 预制体没有配置 Padding 也能生效。
    /// </summary>
    private void EnsureContentPadding()
    {
        if (content == null) return;

        var layout = content.GetComponent<VerticalLayoutGroup>();
        if (layout == null) return;

        var requiredPadding = Mathf.Max(0f, bottomContentPadding);
        if (layout.padding.bottom < requiredPadding)
        {
            layout.padding.bottom = Mathf.CeilToInt(requiredPadding);
        }
    }

    /// <summary>
    /// 在 Content 末尾创建一个只参与布局、不参与渲染的空白项。
    /// </summary>
    private void AddBottomSpacer()
    {
        if (content == null) return;

        var spacerObject = new GameObject("ChatBottomSpacer", typeof(RectTransform), typeof(LayoutElement));
        spacerObject.transform.SetParent(content, false);
        var spacerLayout = spacerObject.GetComponent<LayoutElement>();
        spacerLayout.minHeight = 200f;
        spacerLayout.preferredHeight = 200f;
        spacerLayout.flexibleHeight = 0f;
    }

    private static void SetText(GameObject root, string objectName, string value)
    {
        foreach (var child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == objectName && child.TryGetComponent<TMP_Text>(out var text))
            {
                text.text = value;
                return;
            }
        }
    }

    private Transform Find(string path)
    {
        return transform.Find(path) ?? FindByName(path.Contains('/') ? path[(path.LastIndexOf('/') + 1)..] : path);
    }

    private Transform FindByName(string objectName)
    {
        foreach (var child in GetComponentsInChildren<Transform>(true))
        {
            if (child.name == objectName) return child;
        }

        return null;
    }


}
#endif
