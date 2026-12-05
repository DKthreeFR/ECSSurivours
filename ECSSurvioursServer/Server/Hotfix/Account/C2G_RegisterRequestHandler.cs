using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;
using MongoDB.Driver;

namespace Fantasy;

/// <summary>处理账号注册：校验输入、检查重复账号、写入 MongoDB。</summary>
public sealed class C2G_RegisterRequestHandler : MessageRPC<C2G_RegisterRequest, G2C_RegisterResponse>
{
    protected override async FTask Run(Session session, C2G_RegisterRequest request,
        G2C_RegisterResponse response, Action reply)
    {
        var accountName = request.AccountName?.Trim().ToLowerInvariant() ?? string.Empty;
        var userName = request.UserName?.Trim() ?? string.Empty;
        var password = request.Password ?? string.Empty;
        //检测注册的账户 用户名 密码是否合法
        if (!AccountRules.IsValidAccountName(accountName) ||
            !AccountRules.IsValidUserName(userName) ||
            !AccountRules.IsValidPassword(password))
        {
            response.ErrorCode = AccountErrorCode.InvalidInput;
            return;
        }

        try
        {
            //确保账号唯一性
            await AccountRepository.EnsureIndex(session.Scene);
            if (await AccountRepository.Find(session.Scene, accountName) != null)
            {
                response.ErrorCode = AccountErrorCode.AccountAlreadyExists;
                return;
            }
            
            //创建出这个账户 这个Create方法会把账户信息直接写入数据库
            var account = await AccountRepository.Create(session.Scene, userName, accountName, password);
            response.AccountId = account.Id;
            response.UserName = account.UserName;

            // 注册成功后立即认证当前连接，保证客户端进入大厅后可以使用好友、房间等账号功能。
            // 这与登录成功后的 Session 绑定保持一致；新账号通常没有旧连接，但仍处理异常重复连接。
            var previousSession = OnlineAccountRegistry.Bind(account.Id, account.UserName, session);
            if (previousSession != null && previousSession.Id != session.Id && !previousSession.IsDisposed)
            {
                var replaced = G2C_AccountReplacedMessage.Create();
                replaced.Reason = "账号已在其他连接登录。";
                previousSession.Send(replaced);
                replaced.Dispose();
                previousSession.Dispose();
            }

            Log.Info($"[Account] Registered: AccountId={account.Id}, AccountName={accountName}");
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Code == 11000)
        {
            // 两个请求同时注册同一账号时，由 MongoDB 唯一索引做最后一道并发保护。
            response.ErrorCode = AccountErrorCode.AccountAlreadyExists;
            Log.Warning($"[Account] Duplicate registration: AccountName={accountName}");
        }
        catch (Exception exception)
        {
            response.ErrorCode = AccountErrorCode.DatabaseFailure;
            Log.Error($"[Account] Register failed: AccountName={accountName}, {exception}");
        }
    }
}
