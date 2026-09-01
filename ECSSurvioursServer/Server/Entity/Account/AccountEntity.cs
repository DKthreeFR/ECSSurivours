using System;
using System.Collections.Generic;
using Fantasy.Entitas;
using Fantasy.Entitas.Interface;
using MemoryPack;

namespace Fantasy;

/// <summary>可持久化的账号资料。密码只保存为带盐哈希，不保存明文。</summary>
[MemoryPackable]
public sealed partial class AccountEntity : Entity, ISupportedSerialize
{
    public string AccountName = string.Empty;
    public string UserName = string.Empty;
    public string PasswordHash = string.Empty;
    public string PasswordSalt = string.Empty;
    /// <summary>好友账号 ID；关系由服务端双向维护。</summary>
    public List<long> FriendAccountIds = new();
    /// <summary>尚未处理的好友申请来源账号 ID。</summary>
    public List<long> PendingFriendRequestIds = new();
    /// <summary>头像资源稳定 ID，客户端据此从资源包加载头像。</summary>
    public string AvatarId = "avatar_default";
    public DateTime CreatedAt;
}
