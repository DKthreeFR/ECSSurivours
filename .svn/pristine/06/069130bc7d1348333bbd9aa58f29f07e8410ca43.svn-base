using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>房间内邀请好友时，服务端直接把在线好友加入当前房间。</summary>
public sealed class C2G_InviteFriendRoomRequestHandler : MessageRPC<C2G_InviteFriendRoomRequest, G2C_InviteFriendRoomResponse>
{
    protected override async FTask Run(Session session, C2G_InviteFriendRoomRequest request,
        G2C_InviteFriendRoomResponse response, Action reply)
    {
        var manager = session.Scene.GetComponent<RoomManagerComponent>();
        var owner = await FriendService.Current(session.Scene, session);
        if (manager == null || owner == null || !manager.TryGetRoomPlayer(session, out var room, out var inviter))
        { response.ErrorCode = FriendErrorCode.RoomRequired; return; }
        if (!FriendService.IsFriend(owner, request.AccountId))
        { response.ErrorCode = FriendErrorCode.NotFriend; return; }
        if (!OnlineAccountRegistry.TryGetSession(request.AccountId, out var targetSession))
        { response.ErrorCode = FriendErrorCode.TargetOffline; return; }
        if (manager.RoomIdsBySessionId.ContainsKey(targetSession.Id))
        { response.ErrorCode = FriendErrorCode.TargetInRoom; return; }
        if (!manager.TryJoinRoom(targetSession, room.Id, out room, out var target, out var errorCode))
        { response.ErrorCode = errorCode; return; }

        response.AccountId = request.AccountId; response.RoomId = room.Id;
        var invite = G2C_InvitedToRoomMessage.Create();
        invite.RoomId = room.Id; invite.RoomPlayerId = target.Id;
        invite.RoomName = room.Name; invite.MaxPlayerCount = room.MaxPlayerCount;
        targetSession.Send(invite); invite.Dispose();
        RoomStateBroadcastHelper.Broadcast(room);
        await FTask.CompletedTask;
    }
}
