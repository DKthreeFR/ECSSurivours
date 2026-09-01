#if FANTASY_UNITY
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>好友私聊窗口，根据发送者选择 Mine/Other 聊天气泡预制体。</summary>
public sealed class ChatPanel : MonoBehaviour
{
    // 聊天气泡的父节点、输入框、发送按钮和当前聊天对象。
    [SerializeField] private Transform content;
    [SerializeField] private TMP_InputField input;
    [SerializeField] private Button sendButton;
    [SerializeField] private Button closeButton;
    private long targetAccountId;
    private int rebuildVersion;
    private bool sending;

    private void Awake()
    {
        // 兼容预制体字段未序列化或节点被替换的情况，运行时按名称补齐引用。
        content ??= Find("ChatScrollView/Viewport/Content") ?? Find("ChatScrollView/Content");
        input ??= Find("ChatInputFiled")?.GetComponent<TMP_InputField>();
        sendButton ??= Find("ChatSendButton")?.GetComponent<Button>();
        closeButton ??= Find("CloseButton")?.GetComponent<Button>();
        // 找到预制体控件并监听网络层的聊天消息事件。
        sendButton?.onClick.AddListener(SendAsync);
        closeButton?.onClick.AddListener(CloseChatPanel);
        var network = FantasyNetworkManager.Instance;
        if (network != null) network.ChatReceived += RebuildAsync;
    }

    private void CloseChatPanel()
    {
        UIManager.Instance?.HidePanel(UiPanelId.Chat);
    }

    private void OnEnable()
    {
        var network = FantasyNetworkManager.Instance;
        if (network != null)
        {
            network.ChatReceived -= RebuildAsync;
            network.ChatReceived += RebuildAsync;
        }

        RebuildAsync();
    }

    private void OnDestroy()
    {
        var network = FantasyNetworkManager.Instance;
        if (network != null) network.ChatReceived -= RebuildAsync;
        sendButton?.onClick.RemoveListener(SendAsync);
        closeButton?.onClick.RemoveListener(CloseChatPanel);
    }

    public void SetTarget(long accountId)
    {
        // 好友条目打开聊天时设置目标账号，然后重建对应会话记录。
        targetAccountId = accountId;
        RebuildAsync();
    }

    private async void SendAsync()
    {
        // 客户端只提交目标账号和文本，好友关系、长度和在线状态由服务端验证。
        var network = FantasyNetworkManager.Instance;
        if (network == null || !network.IsLoggedIn || !network.IsConnected)
        {
            TipPanel.Show("当前未登录或网络连接已断开。");
            return;
        }

        if (targetAccountId == 0)
        {
            TipPanel.Show("请先选择聊天对象。");
            return;
        }

        if (input == null || string.IsNullOrWhiteSpace(input.text)) return;
        if (sending) return;

        sending = true;
        if (sendButton != null) sendButton.interactable = false;
        var contentText = input.text.Trim();
        try
        {
            using var response = await network.SendChat(targetAccountId, contentText);
            if (response == null)
            {
                TipPanel.Show("发送失败：网络连接不可用。");
                return;
            }

            if (response.ErrorCode != 0)
            {
                TipPanel.Show($"发送失败：{response.ErrorCode}");
                return;
            }

            input.text = string.Empty;
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[ChatPanel] 发送聊天异常: {exception.Message}", this);
            TipPanel.Show("发送失败：网络连接异常。");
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
        var network = FantasyNetworkManager.Instance;
        if (content == null || network == null || UIManager.Instance == null) return;
        var version = ++rebuildVersion;
        var selectedTarget = targetAccountId;
        // 刷新前删除旧气泡，确保不会重复显示。
        for (var i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
        foreach (var message in network.Chats)
        {
            if (selectedTarget != 0 && message.FromAccountId != selectedTarget && message.ToAccountId != selectedTarget) continue;
            // 根据发送者账号决定使用我方气泡还是对方气泡。
            var address = message.FromAccountId == network.AccountId ? "MineChatLine" : "OtherChatLine";
            var prefab = await UIManager.Instance.GetAssetAsync<GameObject>(address);
            if (version != rebuildVersion || selectedTarget != targetAccountId || !isActiveAndEnabled) return;
            if (prefab == null) continue;
            var instance = Instantiate(prefab, content, false);
            SetText(instance, "PlayerChatText", message.Content);
            SetText(instance, "PlayerUsername", message.FromUserName);
        }

        Debug.Log($"[ChatPanel] 重建聊天记录: Target={selectedTarget}, Count={content.childCount}", this);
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
