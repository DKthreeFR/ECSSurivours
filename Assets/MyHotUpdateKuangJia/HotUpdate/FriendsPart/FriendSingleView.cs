#if FANTASY_UNITY
// 红点开关：保留下一行启用；注释掉下一行即可在热更版本中关闭整个未读红点系统。
#define FRIEND_CHAT_UNREAD_BADGE

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>单个好友条目，按当前场景切换聊天、邀请和删除按钮。</summary>
public sealed class FriendSingleView : MonoBehaviour
{
    // 服务端分配的账号 ID，后续删除、聊天和邀请都使用它。
    private long accountId;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private Button talkButton;
    [SerializeField] private Button deleteButton;
    [SerializeField] private Button inviteButton;
    [SerializeField] private GameObject unreadBadge;
    [SerializeField] private TMP_Text unreadCountText;

    public void Configure(NetworkFriendSnapshot data, bool deleteMode = false)
    {
        // 用一次好友快照填充文本，并绑定当前条目的三个操作按钮。
        accountId = data.AccountId;
        if (nameText != null) nameText.text = data.UserName;
        if (statusText != null) statusText.text = data.IsOnline ? "在线" : "离线";

        talkButton?.onClick.AddListener(OpenChatAsync);
        deleteButton?.onClick.AddListener(DeleteAsync);
        inviteButton?.onClick.AddListener(InviteAsync);

        // 大厅只能聊天，房间内只能邀请；删除模式由 FriendsPanel 单独切换。
        var inRoom = FriendsRuntime.Service != null && FriendsRuntime.Service.RoomId != 0;
        talkButton?.gameObject.SetActive(!inRoom && !deleteMode);
        inviteButton?.gameObject.SetActive(inRoom && !deleteMode);
        deleteButton?.gameObject.SetActive(deleteMode);

        unreadBadge ??= FindByName("UnreadBadge")?.gameObject;
        unreadCountText ??= FindByName("CountText")?.GetComponent<TMP_Text>();
        RefreshUnreadBadge();
    }

    private async void DeleteAsync()
    {
        // 删除请求成功后服务端会推送双方的新好友快照。
        var service = FriendsRuntime.Service;
        if (service == null) return;
        var result = await service.DeleteFriendAsync(accountId);
        if (!result.Succeeded) FriendsRuntime.Ui?.ShowTip($"删除失败：{result.ErrorCode}");
    }

    private async void OpenChatAsync()
    {
        FriendChatUnreadStore.MarkRead(accountId);
        SetUnreadBadge(0);
        // 等待 UIManager 真正创建聊天面板，再设置目标账号，避免只等待一帧导致目标丢失。
        if (FriendsRuntime.Ui == null) return;
        var panel = await FriendsRuntime.Ui.GetPanelAsync(FriendsUiPanel.Chat);
        if (panel == null) return;
        var chatPanel = panel.GetComponent<ChatPanel>() ?? panel.AddComponent<ChatPanel>();
        chatPanel.SetTarget(accountId);
    }

    private void RefreshUnreadBadge() => SetUnreadBadge(FriendChatUnreadStore.GetUnread(accountId));

    private void SetUnreadBadge(int unread)
    {
        var show = unread > 0;
        if (unreadBadge != null) unreadBadge.SetActive(show);
        if (unreadCountText != null) unreadCountText.text = unread > 99 ? "99+" : unread.ToString();
    }

    private Transform FindByName(string objectName)
    {
        foreach (var child in GetComponentsInChildren<Transform>(true))
            if (child.name == objectName) return child;
        return null;
    }

    private async void InviteAsync()
    {
        // 邀请由服务端直接把在线好友加入当前房间。
        var service = FriendsRuntime.Service;
        if (service == null) return;
        var result = await service.InviteFriendAsync(accountId);
        if (!result.Succeeded) FriendsRuntime.Ui?.ShowTip($"邀请失败：{result.ErrorCode}");
    }
}

/// <summary>
/// 好友聊天未读状态。只保存本次登录期间的客户端状态，不修改协议和服务端数据。
/// 放在已纳入 HotUpdate 编译清单的脚本中，保证生成 DLL 时包含该状态。
/// </summary>
public static class FriendChatUnreadStore
{
#if FRIEND_CHAT_UNREAD_BADGE
    private readonly struct ChatKey : IEquatable<ChatKey>
    {
        private readonly long from;
        private readonly long to;
        private readonly long sentAt;
        private readonly string content;

        public ChatKey(NetworkChatSnapshot message)
        {
            from = message.FromAccountId;
            to = message.ToAccountId;
            sentAt = message.SentAtUnixMs;
            content = message.Content ?? string.Empty;
        }

        public bool Equals(ChatKey other) => from == other.from && to == other.to &&
                                             sentAt == other.sentAt && content == other.content;
        public override bool Equals(object obj) => obj is ChatKey other && Equals(other);
        public override int GetHashCode()
        {
            unchecked
            {
                var hash = 17;
                hash = hash * 31 + from.GetHashCode();
                hash = hash * 31 + to.GetHashCode();
                hash = hash * 31 + sentAt.GetHashCode();
                hash = hash * 31 + (content?.GetHashCode() ?? 0);
                return hash;
            }
        }
    }

    private static IFriendsRuntime service;
    private static long ownerAccountId;
    private static long activeConversation;
    private static readonly HashSet<ChatKey> seenMessages = new HashSet<ChatKey>();
    private static readonly Dictionary<long, int> unreadByAccount = new Dictionary<long, int>();

    public static void Attach(IFriendsRuntime runtime)
    {
        var currentAccountId = runtime?.AccountId ?? 0;
        if (ReferenceEquals(service, runtime) && ownerAccountId == currentAccountId) return;
        Detach();
        service = runtime;
        ownerAccountId = currentAccountId;
        if (service == null) return;

        service.ChatReceived += OnChatReceived;
        // 首次打开好友面板时，补记面板未打开期间已进入网络缓存的外来消息。
        // 这样玩家在大厅收到消息后，随后打开好友面板也能看到对应红点。
        SeedExistingMessages();
    }

    public static void Detach()
    {
        if (service != null) service.ChatReceived -= OnChatReceived;
        service = null;
        ownerAccountId = 0;
        activeConversation = 0;
        seenMessages.Clear();
        unreadByAccount.Clear();
    }

    public static int GetUnread(long accountId) =>
        unreadByAccount.TryGetValue(accountId, out var count) ? count : 0;

    public static void MarkRead(long accountId)
    {
        if (accountId > 0) unreadByAccount.Remove(accountId);
    }

    public static void SetActiveConversation(long accountId)
    {
        activeConversation = accountId > 0 ? accountId : 0;
        if (activeConversation > 0) MarkRead(activeConversation);
    }

    public static void ClearActiveConversation() => activeConversation = 0;

    private static void SeedExistingMessages()
    {
        if (service?.Chats == null) return;
        foreach (var message in service.Chats)
        {
            // 先写入已见集合，保证后续 ChatReceived 扫描同一条消息时不会重复累计。
            if (!seenMessages.Add(new ChatKey(message))) continue;
            AddUnreadIfNeeded(message);
        }
    }

    private static void OnChatReceived()
    {
        if (service?.Chats == null) return;
        foreach (var message in service.Chats)
        {
            if (!seenMessages.Add(new ChatKey(message))) continue;
            AddUnreadIfNeeded(message);
        }
    }

    /// <summary>
    /// 统一处理“已有缓存消息”和“刚到达消息”的未读判定，避免两个入口的规则不一致。
    /// </summary>
    private static void AddUnreadIfNeeded(NetworkChatSnapshot message)
    {
        // 自己的消息和当前正在查看会话的新消息都不产生未读。
        if (message.FromAccountId == service.AccountId || message.FromAccountId <= 0 ||
            message.FromAccountId == activeConversation) return;

        unreadByAccount.TryGetValue(message.FromAccountId, out var count);
        unreadByAccount[message.FromAccountId] = Math.Min(count + 1, 999);
    }
#else
    // 关闭宏时保留相同 API，避免其它热更脚本需要改动。
    public static void Attach(IFriendsRuntime runtime) { }
    public static void Detach() { }
    public static int GetUnread(long accountId) => 0;
    public static void MarkRead(long accountId) { }
    public static void SetActiveConversation(long accountId) { }
    public static void ClearActiveConversation() { }
#endif
}
#endif
