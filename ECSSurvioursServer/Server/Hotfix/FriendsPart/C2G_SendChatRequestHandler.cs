using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

public sealed class C2G_SendChatRequestHandler : MessageRPC<C2G_SendChatRequest, G2C_SendChatResponse>
{
    protected override async FTask Run(Session session, C2G_SendChatRequest request,
        G2C_SendChatResponse response, Action reply)
    {
        var owner = await FriendService.Current(session.Scene, session);
        if (owner == null)
        {
            response.ErrorCode = FriendErrorCode.NotFriend;
            Log.Warning($"[Chat] Send rejected: current account unavailable, SessionId={session.Id}, TargetId={request.ToAccountId}");
            return;
        }

        var target = await AccountRepository.FindById(session.Scene, request.ToAccountId);
        var content = request.Content?.Trim() ?? string.Empty;
        if (target == null || !FriendService.IsFriend(owner, target.Id))
        {
            response.ErrorCode = FriendErrorCode.NotFriend;
            Log.Warning($"[Chat] Send rejected: not friends or target missing, OwnerId={owner.Id}, TargetId={request.ToAccountId}");
            return;
        }
        if (content.Length == 0 || content.Length > 300)
        { response.ErrorCode = FriendErrorCode.ChatEmpty; return; }
        if (!OnlineAccountRegistry.TryGetSession(target.Id, out var targetSession))
        {
            response.ErrorCode = FriendErrorCode.TargetOffline;
            Log.Info($"[Chat] Send rejected: target offline, OwnerId={owner.Id}, TargetId={target.Id}");
            return;
        }

        var sentAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        // 每个连接必须使用独立的对象池消息；同一个消息发送给第一个 Session 后可能已经被回收。
        SendChatMessage(session, owner.Id, owner.UserName, target.Id, content, sentAt);
        if (targetSession.Id != session.Id)
        {
            SendChatMessage(targetSession, owner.Id, owner.UserName, target.Id, content, sentAt);
        }

        response.ToAccountId = target.Id;
        Log.Info($"[Chat] Sent: From={owner.Id}, To={target.Id}, Length={content.Length}");
        await FTask.CompletedTask;
    }

    private static void SendChatMessage(
        Session receiver,
        long fromAccountId,
        string fromUserName,
        long toAccountId,
        string content,
        long sentAt)
    {
        var message = G2C_ChatMessage.Create();
        message.FromAccountId = fromAccountId;
        message.FromUserName = fromUserName ?? string.Empty;
        message.ToAccountId = toAccountId;
        message.Content = content;
        message.SentAtUnixMs = sentAt;

        try
        {
            receiver.Send(message);
        }
        finally
        {
            // 与其他服务端广播保持一致：发送完成后释放本次独立消息实例。
            message.Dispose();
        }
    }
}
