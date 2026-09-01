using System.Collections.Generic;
using Fantasy.Network;

namespace Fantasy;

/// <summary>
/// 记录当前服务端进程中每个账号对应的唯一在线 Session。
/// 账号登录成功后，新连接会替换旧连接；Session 销毁时再按 SessionId 移除记录。
/// </summary>
public static class OnlineAccountRegistry
{
    private static readonly Dictionary<long, Session> SessionsByAccount = new();
    private static readonly Dictionary<long, long> AccountsBySession = new();
    private static readonly Dictionary<long, string> UserNamesBySession = new();
    private static readonly object SyncRoot = new();

    /// <summary>
    /// 绑定新连接，并返回同账号之前的旧连接。
    /// </summary>
    public static Session? Bind(long accountId, string userName, Session current)
    {
        lock (SyncRoot)
        {
            // 同一连接重新登录其他账号时，先释放它的旧账号占用。
            if (AccountsBySession.TryGetValue(current.Id, out var previousAccount) &&
                previousAccount != accountId)
            {
                SessionsByAccount.Remove(previousAccount);
            }

            if (SessionsByAccount.TryGetValue(accountId, out var previous) &&
                previous != null && previous.Id != current.Id)
            {
                SessionsByAccount[accountId] = current;
                AccountsBySession[current.Id] = accountId;
                UserNamesBySession[current.Id] = userName ?? string.Empty;
                AccountsBySession.Remove(previous.Id);
                UserNamesBySession.Remove(previous.Id);
                return previous;
            }

            SessionsByAccount[accountId] = current;
            AccountsBySession[current.Id] = accountId;
            UserNamesBySession[current.Id] = userName ?? string.Empty;
            return null;
        }
    }

    /// <summary>按已认证的 Session 读取公开显示名。</summary>
    public static bool TryGetUserName(long sessionId, out string userName)
    {
        lock (SyncRoot)
        {
            return UserNamesBySession.TryGetValue(sessionId, out userName!);
        }
    }

    /// <summary>按账号取得当前在线连接，用于好友状态、私聊和房间邀请。</summary>
    public static bool TryGetSession(long accountId, out Session session)
    {
        lock (SyncRoot)
        {
            if (SessionsByAccount.TryGetValue(accountId, out var value) &&
                value != null && !value.IsDisposed)
            {
                session = value;
                return true;
            }
        }

        session = null!;
        return false;
    }

    public static bool TryGetAccountId(long sessionId, out long accountId)
    {
        lock (SyncRoot)
        {
            return AccountsBySession.TryGetValue(sessionId, out accountId);
        }
    }

    public static bool IsOnline(long accountId) => TryGetSession(accountId, out _);

    /// <summary>Session 断开时按连接 ID 清除绑定，避免误删新连接。</summary>
    public static void RemoveBySession(long sessionId)
    {
        lock (SyncRoot)
        {
            if (AccountsBySession.Remove(sessionId, out var accountId))
            {
                UserNamesBySession.Remove(sessionId);
                if (SessionsByAccount.TryGetValue(accountId, out var session) &&
                    session != null && session.Id == sessionId)
                {
                    SessionsByAccount.Remove(accountId);
                }
                return;
            }

            // 兼容注册表在旧版本运行期间没有反向索引的情况。
            long accountIdToRemove = 0;
            foreach (var pair in SessionsByAccount)
            {
                if (pair.Value != null && pair.Value.Id == sessionId)
                {
                    accountIdToRemove = pair.Key;
                    break;
                }
            }

            if (accountIdToRemove != 0)
            {
                SessionsByAccount.Remove(accountIdToRemove);
            }
            UserNamesBySession.Remove(sessionId);
        }
    }
}
