using System.Collections.Generic;
using Fantasy.Network;

namespace Fantasy;

/// <summary>好友模块的服务端业务工具：关系持久化、快照和在线状态都在这里处理。</summary>
public static class FriendService
{
    public static async Fantasy.Async.FTask<AccountEntity?> Current(Scene scene, Session session)
    {
        if (!OnlineAccountRegistry.TryGetAccountId(session.Id, out var id))
        {
            Log.Warning($"[Friends] Current account lookup failed: SessionId={session.Id}, registry binding missing");
            return null;
        }

        var account = await AccountRepository.FindById(scene, id);
        if (account == null)
        {
            Log.Warning($"[Friends] Current account lookup failed: SessionId={session.Id}, AccountId={id}, database entity missing");
        }
        else
        {
            // 兼容早期没有好友字段的账号文档，避免旧数据导致处理器空引用。
            account.FriendAccountIds ??= new List<long>();
            account.PendingFriendRequestIds ??= new List<long>();
        }

        return account;
    }

    public static async Fantasy.Async.FTask SendSnapshot(Scene scene, Session session, AccountEntity account)
    {
        // 主动通知必须使用 IMessage；G2C_FriendsSnapshotResponse 只能作为查询 RPC 的响应。
        var message = G2C_FriendsSnapshotMessage.Create();
        foreach (var id in account.FriendAccountIds)
        {
            var friend = await AccountRepository.FindById(scene, id);
            if (friend == null) continue;
            var item = FriendState.Create();
            item.AccountId = friend.Id;
            item.UserName = friend.UserName;
            item.AvatarId = friend.AvatarId;
            item.IsOnline = OnlineAccountRegistry.IsOnline(friend.Id);
            message.Friends.Add(item);
        }

        foreach (var id in account.PendingFriendRequestIds)
        {
            var requester = await AccountRepository.FindById(scene, id);
            if (requester == null) continue;
            var item = FriendRequestState.Create();
            item.AccountId = requester.Id;
            item.UserName = requester.UserName;
            item.AvatarId = requester.AvatarId;
            message.Requests.Add(item);
        }

        session.Send(message);
        message.Dispose();
        await Fantasy.Async.FTask.CompletedTask;
    }

    public static bool IsFriend(AccountEntity account, long id) => account.FriendAccountIds.Contains(id);

    public static async Fantasy.Async.FTask NotifyFriend(Scene scene, long accountId)
    {
        if (!OnlineAccountRegistry.TryGetSession(accountId, out var session)) return;
        var account = await AccountRepository.FindById(scene, accountId);
        if (account != null) await SendSnapshot(scene, session, account);
    }
}
