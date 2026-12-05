using System.Collections.Generic;
using Fantasy.Network;

namespace Fantasy;

/// <summary>
/// 记录当前服务端进程中每个账号对应的唯一在线 Session。
/// 账号登录成功后，新连接会替换旧连接；Session 销毁时再按 SessionId 移除记录。
/// </summary>
public static class OnlineAccountRegistry
{
    //通过 AccountId 找 Session。用于好友系统、私聊、踢人等需要向指定账号发消息的场景。
    private static readonly Dictionary<long, Session> SessionsByAccount = new();
    //通过 SessionId 找 AccountId。用于网络层收到消息时，快速知道这个连接属于哪个账号。
    private static readonly Dictionary<long, long> AccountsBySession = new();
    //通过 SessionId 找 UserName。用于快速读取显示名称，避免每次都去查数据库或实体。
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
            //通过SessionId寻找AccoutID,同一个Session登陆不同账号时 先找出它先前账号是不是不等于新登陆的账号 是的话先释放先前账号
            if (AccountsBySession.TryGetValue(current.Id, out var previousAccount) &&
                previousAccount != accountId)
            {
                SessionsByAccount.Remove(previousAccount);
            }
            //通过账号Id查询登陆的SessionId是否是一个让人 比如现在有两个都登陆了同一个账号 就通过这个查询后一个登陆的人的Session是否是先前哪个，如果不是
            // 则说明发生了顶号
            if (SessionsByAccount.TryGetValue(accountId, out var previous) &&
                previous != null && previous.Id != current.Id)
            {
                //更新各个表的状态
                SessionsByAccount[accountId] = current;
                AccountsBySession[current.Id] = accountId;
                UserNamesBySession[current.Id] = userName ?? string.Empty;
                AccountsBySession.Remove(previous.Id);
                UserNamesBySession.Remove(previous.Id);
                return previous;
            }
            
            //如果都没有以上问题 则直接将账号ID和Session进行绑定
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
