using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

public sealed class C2G_AddFriendRequestHandler : MessageRPC<C2G_AddFriendRequest, G2C_AddFriendResponse>
{
    protected override async FTask Run(Session session, C2G_AddFriendRequest request,
        G2C_AddFriendResponse response, Action reply)
    {
        //查询主动添加方
        var owner = await FriendService.Current(session.Scene, session);
        if (owner == null)
        {
            response.ErrorCode = FriendErrorCode.TargetNotFound;
            Log.Warning($"[Friends] Add rejected: current account unavailable, SessionId={session.Id}, RequestedAccountId={request.AccountId}");
            return;
        }
        
        //查询被添加方
        var target = await AccountRepository.FindById(session.Scene, request.AccountId);
        if (target == null)
        {
            response.ErrorCode = FriendErrorCode.TargetNotFound;
            Log.Warning($"[Friends] Add rejected: target account not found, OwnerId={owner.Id}, TargetId={request.AccountId}");
            return;
        }

        Log.Info($"[Friends] Add request: OwnerId={owner.Id}, TargetId={target.Id}, " +
                 $"OwnerPending={owner.PendingFriendRequestIds.Count}, TargetPending={target.PendingFriendRequestIds.Count}");
        //不可以添加自己
        if (owner.Id == target.Id) { response.ErrorCode = FriendErrorCode.CannotAddSelf; return; }
        //判断添加方和被添加方是不是已经是好友关系
        if (FriendService.IsFriend(owner, target.Id))
        {
            // 重复点击已经是好友的目标时按幂等成功处理，不重复写入关系。
            response.AccountId = target.Id;
            return;
        }

        // 如果双方曾经互相发过申请，新的主动申请应清掉自己的旧“收到申请”记录，
        // 避免申请方的申请列表出现对方残留条目。
        owner.PendingFriendRequestIds.Remove(target.Id);

        // 已存在的申请允许重发：移除旧记录后重新加入，保持请求顺序并且不返回 20003。
        target.PendingFriendRequestIds.Remove(owner.Id);
        target.PendingFriendRequestIds.Add(owner.Id);
        await AccountRepository.Save(session.Scene, target);
        await AccountRepository.Save(session.Scene, owner);
        response.AccountId = target.Id;
        await FriendService.NotifyFriend(session.Scene, owner.Id);
        await FriendService.NotifyFriend(session.Scene, target.Id);
        Log.Info($"[Friends] Request stored: OwnerId={owner.Id}, TargetId={target.Id}, " +
                 $"TargetPending={target.PendingFriendRequestIds.Count}");
    }
}
