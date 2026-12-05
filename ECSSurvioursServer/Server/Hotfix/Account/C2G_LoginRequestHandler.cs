using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>处理账号登录：按账号查询并在服务端比较密码哈希。</summary>
public sealed class C2G_LoginRequestHandler : MessageRPC<C2G_LoginRequest, G2C_LoginResponse>
{
    protected override async FTask Run(Session session, C2G_LoginRequest request,
        G2C_LoginResponse response, Action reply)
    {
        var accountName = request.AccountName?.Trim().ToLowerInvariant() ?? string.Empty;
        var password = request.Password ?? string.Empty;
        //检查是不是可行的账户或密码
        if (!AccountRules.IsValidAccountName(accountName) || !AccountRules.IsValidPassword(password))
        {
            response.ErrorCode = AccountErrorCode.InvalidInput;
            return;
        }

        try
        {
            //确认账号唯一性
            await AccountRepository.EnsureIndex(session.Scene);
            var account = await AccountRepository.Find(session.Scene, accountName);
            if (account == null)
            {
                response.ErrorCode = AccountErrorCode.AccountNotFound;
                return;
            }

            if (!AccountPasswordHasher.Verify(password, account.PasswordHash, account.PasswordSalt))
            {
                response.ErrorCode = AccountErrorCode.WrongPassword;
                return;
            }

            response.AccountId = account.Id;
            response.UserName = account.UserName;

            // 同账号只保留最后一次登录；旧连接会收到通知并被断开。
            var previousSession = OnlineAccountRegistry.Bind(account.Id, account.UserName, session);
            if (previousSession != null && !previousSession.IsDisposed)
            {
                var previousSessionId = previousSession.Id;
                var replaced = G2C_AccountReplacedMessage.Create();
                replaced.Reason = "账号已在其他连接登录。";
                previousSession.Send(replaced);
                replaced.Dispose();
                // 给 KCP 一个刷新发送队列的机会，确保旧客户端能先收到通知。
                await session.Scene.TimerComponent.Net.WaitAsync(100);
                previousSession.Dispose();
                Log.Info($"[Account] Replaced old session: AccountId={account.Id}, OldSessionId={previousSessionId}, NewSessionId={session.Id}");
            }

            Log.Info($"[Account] Login: AccountId={account.Id}, AccountName={accountName}");
        }
        catch (Exception exception)
        {
            response.ErrorCode = AccountErrorCode.DatabaseFailure;
            Log.Error($"[Account] Login failed: AccountName={accountName}, {exception}");
        }
    }
}
