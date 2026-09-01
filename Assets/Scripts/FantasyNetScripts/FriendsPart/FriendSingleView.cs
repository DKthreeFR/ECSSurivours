#if FANTASY_UNITY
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
        var inRoom = FantasyNetworkManager.Instance != null && FantasyNetworkManager.Instance.RoomId != 0;
        talkButton?.gameObject.SetActive(!inRoom && !deleteMode);
        inviteButton?.gameObject.SetActive(inRoom && !deleteMode);
        deleteButton?.gameObject.SetActive(deleteMode);
    }

    private async void DeleteAsync()
    {
        // 删除请求成功后服务端会推送双方的新好友快照。
        var network = FantasyNetworkManager.Instance;
        if (network == null) return;
        using var response = await network.DeleteFriend(accountId);
        if (response != null && response.ErrorCode != 0) TipPanel.Show($"删除失败：{response.ErrorCode}");
    }

    private async void OpenChatAsync()
    {
        // 等待 UIManager 真正创建聊天面板，再设置目标账号，避免只等待一帧导致目标丢失。
        if (UIManager.Instance == null) return;
        var panel = await UIManager.Instance.GetPanelAsync(UiPanelId.Chat);
        if (panel == null) return;
        var chatPanel = panel.GetComponent<ChatPanel>() ?? panel.AddComponent<ChatPanel>();
        chatPanel.SetTarget(accountId);
    }

    private async void InviteAsync()
    {
        // 邀请由服务端直接把在线好友加入当前房间。
        var network = FantasyNetworkManager.Instance;
        if (network == null) return;
        using var response = await network.InviteFriend(accountId);
        if (response != null && response.ErrorCode != 0) TipPanel.Show($"邀请失败：{response.ErrorCode}");
    }
}
#endif
