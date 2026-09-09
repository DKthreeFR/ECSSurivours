using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>好友列表/申请列表的客户端纯值快照。</summary>
public sealed class NetworkFriendSnapshot
{
    // 好友公开资料：不包含密码等敏感账号信息。
    public long AccountId { get; }
    public string UserName { get; }
    public string AvatarId { get; }
    public bool IsOnline { get; }
    public NetworkFriendSnapshot(long id, string name, string avatar, bool online)
    {
        AccountId = id;
        UserName = name ?? string.Empty;
        AvatarId = avatar ?? string.Empty;
        IsOnline = online;
    }
}
public sealed class NetworkFriendRequestSnapshot
{
    // 尚未处理的好友申请，只保存申请人的公开资料。
    public long AccountId { get; }
    public string UserName { get; }
    public string AvatarId { get; }
    public NetworkFriendRequestSnapshot(long id, string name, string avatar)
    {
        AccountId = id;
        UserName = name ?? string.Empty;
        AvatarId = avatar ?? string.Empty;
    }
}
public readonly struct NetworkChatSnapshot
{
    // 一条已经从 Fantasy 网络消息复制出的普通 C# 聊天记录。
    public readonly long FromAccountId, ToAccountId, SentAtUnixMs;
    public readonly string FromUserName, Content;
    public NetworkChatSnapshot(long from, string name, long to, string content, long at)
    {
        FromAccountId = from;
        FromUserName = name ?? string.Empty;
        ToAccountId = to;
        Content = content ?? string.Empty;
        SentAtUnixMs = at;
    }
}

/// <summary>好友或聊天操作的统一结果，不暴露 Fantasy 响应对象。</summary>
public readonly struct FriendsOperationResult
{
    public readonly int ErrorCode;
    public bool Succeeded => ErrorCode == 0;

    public FriendsOperationResult(int errorCode)
    {
        ErrorCode = errorCode;
    }
}

/// <summary>固定网络层向热更新好友 UI 提供的最小服务接口。</summary>
public interface IFriendsRuntime
{
    bool IsLoggedIn { get; }
    bool IsConnected { get; }
    long RoomId { get; }
    long AccountId { get; }
    string UserName { get; }
    IReadOnlyList<NetworkFriendSnapshot> Friends { get; }
    IReadOnlyList<NetworkFriendRequestSnapshot> FriendRequests { get; }
    IReadOnlyList<NetworkChatSnapshot> Chats { get; }
    event Action FriendsChanged;
    event Action ChatReceived;
    Task<FriendsOperationResult> QueryFriendsAsync();
    Task<FriendsOperationResult> AddFriendAsync(long accountId);
    Task<FriendsOperationResult> DeleteFriendAsync(long accountId);
    Task<FriendsOperationResult> RespondFriendAsync(long accountId, bool accept);
    Task<FriendsOperationResult> InviteFriendAsync(long accountId);
    Task<FriendsOperationResult> SendChatAsync(long accountId, string content);
}

/// <summary>好友 UI 使用的稳定面板标识，避免引用主工程 UiPanelId。</summary>
public enum FriendsUiPanel
{
    Friends,
    Chat,
    Tip
}

/// <summary>固定 UI 层向热更新好友脚本提供的最小宿主接口。</summary>
public interface IFriendsUiRuntime
{
    Task<GameObject> GetPanelAsync(FriendsUiPanel panel);
    Task<GameObject> GetAssetAsync(string address);
    void HidePanel(FriendsUiPanel panel);
    void ShowTip(string text);
}

/// <summary>固定程序集启动后注册的好友运行时服务入口。</summary>
public static class FriendsRuntime
{
    public static IFriendsRuntime Service { get; private set; }
    public static IFriendsUiRuntime Ui { get; private set; }

    public static void SetService(IFriendsRuntime service) => Service = service;

    public static void ClearService(IFriendsRuntime service)
    {
        if (service == null || ReferenceEquals(Service, service)) Service = null;
    }

    public static void SetUi(IFriendsUiRuntime ui) => Ui = ui;

    public static void ClearUi(IFriendsUiRuntime ui)
    {
        if (ui == null || ReferenceEquals(Ui, ui)) Ui = null;
    }
}
