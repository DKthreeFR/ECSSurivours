using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

public sealed class C2G_DeleteFriendRequestHandler : MessageRPC<C2G_DeleteFriendRequest, G2C_DeleteFriendResponse>
{
    protected override async FTask Run(Session session, C2G_DeleteFriendRequest request,
        G2C_DeleteFriendResponse response, Action reply)
    {
        var owner = await FriendService.Current(session.Scene, session);
        var target = await AccountRepository.FindById(session.Scene, request.AccountId);
        if (owner == null || target == null || !owner.FriendAccountIds.Remove(target.Id))
        { response.ErrorCode = FriendErrorCode.FriendNotFound; return; }
        target.FriendAccountIds.Remove(owner.Id);
        await AccountRepository.Save(session.Scene, owner);
        await AccountRepository.Save(session.Scene, target);
        response.AccountId = target.Id;
        await FriendService.NotifyFriend(session.Scene, owner.Id);
        await FriendService.NotifyFriend(session.Scene, target.Id);
    }
}
