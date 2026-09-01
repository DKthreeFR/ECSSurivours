using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

public sealed class C2G_QueryFriendsRequestHandler : MessageRPC<C2G_QueryFriendsRequest, G2C_FriendsSnapshotResponse>
{
    protected override async FTask Run(Session session, C2G_QueryFriendsRequest request,
        G2C_FriendsSnapshotResponse response, Action reply)
    {
        var account = await FriendService.Current(session.Scene, session);
        if (account == null)
        {
            response.ErrorCode = FriendErrorCode.TargetNotFound;
            Log.Warning($"[Friends] Query rejected: current account unavailable, SessionId={session.Id}");
            return;
        }

        Log.Info($"[Friends] Query: AccountId={account.Id}, Friends={account.FriendAccountIds.Count}, " +
                 $"Pending={account.PendingFriendRequestIds.Count}");

        foreach (var id in account.FriendAccountIds)
        {
            var friend = await AccountRepository.FindById(session.Scene, id);
            if (friend == null)
            {
                Log.Warning($"[Friends] Query skipped missing friend: OwnerId={account.Id}, FriendId={id}");
                continue;
            }

            var item = FriendState.Create();
            item.AccountId = friend.Id;
            item.UserName = friend.UserName;
            item.AvatarId = friend.AvatarId;
            item.IsOnline = OnlineAccountRegistry.IsOnline(friend.Id);
            response.Friends.Add(item);
        }

        foreach (var id in account.PendingFriendRequestIds)
        {
            var requester = await AccountRepository.FindById(session.Scene, id);
            if (requester == null)
            {
                Log.Warning($"[Friends] Query skipped missing requester: OwnerId={account.Id}, RequesterId={id}");
                continue;
            }

            var item = FriendRequestState.Create();
            item.AccountId = requester.Id;
            item.UserName = requester.UserName;
            item.AvatarId = requester.AvatarId;
            response.Requests.Add(item);
        }

        Log.Info($"[Friends] Query result: AccountId={account.Id}, Friends={response.Friends.Count}, Requests={response.Requests.Count}");
    }
}
