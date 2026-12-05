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

        await FriendService.FillSnapshot(session.Scene, account, response.Friends, response.Requests);

        Log.Info($"[Friends] Query result: AccountId={account.Id}, Friends={response.Friends.Count}, Requests={response.Requests.Count}");
    }
}
