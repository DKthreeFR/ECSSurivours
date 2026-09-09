#if FANTASY_UNITY
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Fantasy;

/// <summary>
/// 把 FantasyNetworkManager 的 Fantasy RPC 转换为热更新程序集可用的纯结果接口。
/// </summary>
public sealed class FantasyFriendsRuntimeAdapter : IFriendsRuntime
{
    private readonly FantasyNetworkManager manager;

    public FantasyFriendsRuntimeAdapter(FantasyNetworkManager manager)
    {
        this.manager = manager;
    }

    public void Dispose()
    {
        FriendsRuntime.ClearService(this);
    }

    public bool IsLoggedIn => manager != null && manager.IsLoggedIn;
    public bool IsConnected => manager != null && manager.IsConnected;
    public long RoomId => manager?.RoomId ?? 0;
    public long AccountId => manager?.AccountId ?? 0;
    public string UserName => manager?.UserName ?? string.Empty;
    public IReadOnlyList<NetworkFriendSnapshot> Friends => manager?.Friends ?? Array.Empty<NetworkFriendSnapshot>();
    public IReadOnlyList<NetworkFriendRequestSnapshot> FriendRequests =>
        manager?.FriendRequests ?? Array.Empty<NetworkFriendRequestSnapshot>();
    public IReadOnlyList<NetworkChatSnapshot> Chats => manager?.Chats ?? Array.Empty<NetworkChatSnapshot>();

    public event Action FriendsChanged
    {
        add { if (manager != null) manager.FriendsChanged += value; }
        remove { if (manager != null) manager.FriendsChanged -= value; }
    }

    public event Action ChatReceived
    {
        add { if (manager != null) manager.ChatReceived += value; }
        remove { if (manager != null) manager.ChatReceived -= value; }
    }

    public async Task<FriendsOperationResult> QueryFriendsAsync()
    {
        if (manager == null) return Failure();
        using var response = await manager.QueryFriends();
        if (response == null) return Failure();
        if (response.ErrorCode == 0) manager.SetFriends(response);
        return new FriendsOperationResult((int)response.ErrorCode);
    }

    public async Task<FriendsOperationResult> AddFriendAsync(long accountId)
    {
        if (manager == null) return Failure();
        using var response = await manager.AddFriend(accountId);
        return Result(response);
    }

    public async Task<FriendsOperationResult> DeleteFriendAsync(long accountId)
    {
        if (manager == null) return Failure();
        using var response = await manager.DeleteFriend(accountId);
        return Result(response);
    }

    public async Task<FriendsOperationResult> RespondFriendAsync(long accountId, bool accept)
    {
        if (manager == null) return Failure();
        using var response = await manager.RespondFriend(accountId, accept);
        return Result(response);
    }

    public async Task<FriendsOperationResult> InviteFriendAsync(long accountId)
    {
        if (manager == null) return Failure();
        using var response = await manager.InviteFriend(accountId);
        return Result(response);
    }

    public async Task<FriendsOperationResult> SendChatAsync(long accountId, string content)
    {
        if (manager == null) return Failure();
        using var response = await manager.SendChat(accountId, content);
        return Result(response);
    }

    private static FriendsOperationResult Result(G2C_AddFriendResponse response) =>
        response == null ? Failure() : new FriendsOperationResult((int)response.ErrorCode);

    private static FriendsOperationResult Result(G2C_DeleteFriendResponse response) =>
        response == null ? Failure() : new FriendsOperationResult((int)response.ErrorCode);

    private static FriendsOperationResult Result(G2C_RespondFriendResponse response) =>
        response == null ? Failure() : new FriendsOperationResult((int)response.ErrorCode);

    private static FriendsOperationResult Result(G2C_InviteFriendRoomResponse response) =>
        response == null ? Failure() : new FriendsOperationResult((int)response.ErrorCode);

    private static FriendsOperationResult Result(G2C_SendChatResponse response) =>
        response == null ? Failure() : new FriendsOperationResult((int)response.ErrorCode);

    private static FriendsOperationResult Failure() => new FriendsOperationResult(-1);
}
#endif
