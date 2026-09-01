using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

public sealed class C2G_RespondFriendRequestHandler : MessageRPC<C2G_RespondFriendRequest, G2C_RespondFriendResponse>
{
    protected override async FTask Run(Session session, C2G_RespondFriendRequest request,
        G2C_RespondFriendResponse response, Action reply)
    {
        var owner = await FriendService.Current(session.Scene, session);
        if (owner == null)
        {
            response.ErrorCode = FriendErrorCode.FriendNotFound;
            Log.Warning($"[Friends] Respond rejected: current account unavailable, SessionId={session.Id}, RequesterId={request.AccountId}");
            return;
        }

        var requester = await AccountRepository.FindById(session.Scene, request.AccountId);
        if (requester == null)
        {
            response.ErrorCode = FriendErrorCode.FriendNotFound;
            Log.Warning($"[Friends] Respond rejected: requester not found, OwnerId={owner.Id}, RequesterId={request.AccountId}");
            return;
        }

        // 接受或拒绝都要删除接收方的待处理记录；已经处理过的重复点击按幂等结果返回。
        var removed = owner.PendingFriendRequestIds.Remove(request.AccountId);
        if (!removed && !FriendService.IsFriend(owner, requester.Id))
        { response.ErrorCode = FriendErrorCode.FriendNotFound; return; }

        // 清除反向残留申请，保证双方申请列表不会继续显示已经处理的关系。
        requester.PendingFriendRequestIds.Remove(owner.Id);

        if (request.Accept)
        {
            if (!owner.FriendAccountIds.Contains(requester.Id)) owner.FriendAccountIds.Add(requester.Id);
            if (!requester.FriendAccountIds.Contains(owner.Id)) requester.FriendAccountIds.Add(owner.Id);
        }

        await AccountRepository.Save(session.Scene, owner);
        await AccountRepository.Save(session.Scene, requester);
        response.AccountId = requester.Id; response.Accept = request.Accept;
        await FriendService.NotifyFriend(session.Scene, owner.Id);
        await FriendService.NotifyFriend(session.Scene, requester.Id);
        Log.Info($"[Friends] Request {(request.Accept ? "accepted" : "rejected")}: " +
                 $"OwnerId={owner.Id}, RequesterId={requester.Id}");
    }
}
