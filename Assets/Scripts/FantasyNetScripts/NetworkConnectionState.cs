using System;
using System.Collections.Generic;
using Unity.Entities;

/// <summary>
/// Unity ECS 可以安全读取的网络连接阶段。
/// 它是数据快照，不持有 Fantasy Session 或其他托管网络对象。
/// </summary>
public enum NetworkConnectionStatus : byte
{
    Disconnected,
    Connecting,
    Connected
}

/// <summary>
/// 网络层写入、ECS/UI 读取的单例状态。
/// 网络身份单独保存在 NetworkPlayerIdentity，避免把连接阶段和玩家身份混成一个状态。
/// </summary>
public struct NetworkConnectionState : IComponentData
{
    public NetworkConnectionStatus Status;
    public int RemotePort;
}

/// <summary>
/// 网络层写入、ECS 读取的当前客户端身份快照。
/// RoomPlayerId 和 RoomId 都由服务端分配；客户端不能通过修改 ECS 数据改变服务端身份。
/// </summary>
public struct NetworkPlayerIdentity : IComponentData
{
    public long RoomId;
    public long RoomPlayerId;
    public bool IsValid;
}

//房间系统做完后的下一步做的就是将本地玩家与服务端房间内的这个玩家绑定在一起
/// <summary>
/// 挂在本地玩家 ECS 实体上的网络身份链接。
/// 它把本地玩法实体和当前房间成员身份关联起来，但不保存 Fantasy Session 或服务端 Entity 引用。
/// </summary>
/// 就是将本地玩家与服务端房间内的这个晚间绑定在一起 通过NetworkPlayerIdentityBindingSystem 进行绑定
public struct NetworkRoomPlayer : IComponentData
{
    public long RoomId;
    public long RoomPlayerId;
    public bool IsValid;
}

/// <summary>
/// 客户端保存的房间成员纯数据快照。
/// 它不引用 Fantasy 的对象池消息、Session 或服务端 Entity，可以安全跨场景保留并交给后续 ECS 桥接。
/// </summary>
public readonly struct NetworkRoomMemberSnapshot
{
    /// <summary>当前房间成员的临时身份。</summary>
    public long RoomPlayerId { get; }

    /// <summary>服务端确认的准备状态。</summary>
    public bool IsReady { get; }

    /// <summary>服务端确认的房主标记。</summary>
    public bool IsOwner { get; }
    public string CharacterId { get; }
    public string WeaponId { get; }
    public bool IsLoadoutReady { get; }
    public bool IsRestartReady { get; }
    public string UserName { get; }
    public IReadOnlyList<NetworkWeaponRuntimeSnapshot> Weapons { get; }

    /// <summary>
    /// 创建一份不可变的房间成员快照。
    /// </summary>
    /// <param name="roomPlayerId">服务端分配的临时房间成员身份。</param>
    /// <param name="isReady">服务端确认的准备状态。</param>
    /// <param name="isOwner">服务端确认的房主标记。</param>
    public NetworkRoomMemberSnapshot(long roomPlayerId, bool isReady, bool isOwner,
        string characterId, string weaponId, bool isLoadoutReady, bool isRestartReady,
        IReadOnlyList<NetworkWeaponRuntimeSnapshot> weapons = null, string userName = null)
    {
        RoomPlayerId = roomPlayerId;
        IsReady = isReady;
        IsOwner = isOwner;
        CharacterId = characterId ?? string.Empty;
        WeaponId = weaponId ?? string.Empty;
        IsLoadoutReady = isLoadoutReady;
        IsRestartReady = isRestartReady;
        UserName = userName ?? string.Empty;
        Weapons = weapons ?? Array.Empty<NetworkWeaponRuntimeSnapshot>();
    }
}

#if FANTASY_UNITY
/// <summary>好友列表/申请列表的客户端纯值快照。</summary>
public sealed class NetworkFriendSnapshot
{
    // 好友公开资料：不包含密码等敏感账号信息。
    public long AccountId { get; }
    public string UserName { get; }
    public string AvatarId { get; }
    public bool IsOnline { get; }
    public NetworkFriendSnapshot(long id, string name, string avatar, bool online)
    {
        AccountId = id;
        UserName = name ?? string.Empty;
        AvatarId = avatar ?? string.Empty;
        IsOnline = online;
    }
}
public sealed class NetworkFriendRequestSnapshot
{
    // 尚未处理的好友申请，只保存申请人的公开资料。
    public long AccountId { get; }
    public string UserName { get; }
    public string AvatarId { get; }
    public NetworkFriendRequestSnapshot(long id, string name, string avatar)
    {
        AccountId = id;
        UserName = name ?? string.Empty;
        AvatarId = avatar ?? string.Empty;
    }
}
public readonly struct NetworkChatSnapshot
{
    // 一条已经从 Fantasy 网络消息复制出的普通 C# 聊天记录。
    public readonly long FromAccountId, ToAccountId, SentAtUnixMs;
    public readonly string FromUserName, Content;
    public NetworkChatSnapshot(long from, string name, long to, string content, long at)
    {
        FromAccountId = from;
        FromUserName = name ?? string.Empty;
        ToAccountId = to;
        Content = content ?? string.Empty;
        SentAtUnixMs = at;
    }
}
#endif

#if FANTASY_UNITY
/// <summary>客户端保存的一枚服务端掉落物纯值快照。</summary>
public sealed class NetworkLootSnapshot
{
    /// <summary>创建不依赖对象池消息的掉落数据。</summary>
    public NetworkLootSnapshot(long dropId, int type, float x, float y, float z, float value,
        long attractedRoomPlayerId)
    {
        DropId = dropId; Type = type; PositionX = x; PositionY = y; PositionZ = z; Value = value;
        AttractedRoomPlayerId = attractedRoomPlayerId;
    }

    public long DropId { get; }
    public int Type { get; }
    public float PositionX { get; }
    public float PositionY { get; }
    public float PositionZ { get; }
    public float Value { get; }
    public long AttractedRoomPlayerId { get; }
}

/// <summary>服务端确认的一次掉落拾取事件。</summary>
public readonly struct NetworkLootPickedSnapshot
{
    public NetworkLootPickedSnapshot(long roomId, long dropId, long roomPlayerId)
    {
        RoomId = roomId;
        DropId = dropId;
        RoomPlayerId = roomPlayerId;
    }

    public long RoomId { get; }
    public long DropId { get; }
    public long RoomPlayerId { get; }
}

/// <summary>服务端发送的一把武器运行时纯值快照。</summary>
public sealed class NetworkWeaponRuntimeSnapshot
{
    public string WeaponId { get; }
    public int Level { get; }
    public int AttackDamage { get; }
    public float Cooldown { get; }
    public float DetectionSize { get; }
    public float BulletMoveSpeed { get; }
    public float RotationSpeed { get; }
    public float OrbitDistance { get; }
    public int OrbitCount { get; }
    public float AttackRange { get; }

    public NetworkWeaponRuntimeSnapshot(string weaponId, int level, int attackDamage,
        float cooldown, float detectionSize, float bulletMoveSpeed, float rotationSpeed,
        float orbitDistance, int orbitCount, float attackRange)
    {
        WeaponId = weaponId ?? string.Empty;
        Level = level;
        AttackDamage = attackDamage;
        Cooldown = cooldown;
        DetectionSize = detectionSize;
        BulletMoveSpeed = bulletMoveSpeed;
        RotationSpeed = rotationSpeed;
        OrbitDistance = orbitDistance;
        OrbitCount = orbitCount;
        AttackRange = attackRange;
    }
}
#endif

#if FANTASY_UNITY
/// <summary>
/// Fantasy 开火消息复制到 Unity 主线程前的纯值快照。
/// 它不保存对象池消息或 Session 引用，只描述一次远端视觉子弹的生成参数。
/// </summary>
public sealed class NetworkWeaponFireSnapshot
{
    public long RoomPlayerId { get; }
    public string WeaponId { get; }
    public float PositionX { get; }
    public float PositionY { get; }
    public float PositionZ { get; }
    public float DirectionX { get; }
    public float DirectionZ { get; }

    public NetworkWeaponFireSnapshot(long roomPlayerId, string weaponId,
        float positionX, float positionY, float positionZ,
        float directionX, float directionZ)
    {
        RoomPlayerId = roomPlayerId;
        WeaponId = weaponId ?? string.Empty;
        PositionX = positionX;
        PositionY = positionY;
        PositionZ = positionZ;
        DirectionX = directionX;
        DirectionZ = directionZ;
    }
}
#endif

/// <summary>
/// ECS 房间成员列表的单个缓冲元素。
/// IsLocal 是客户端根据自己的 RoomPlayerId 推导出的本地视图，不是客户端可提交给服务端的权限字段。
/// </summary>
public struct NetworkRoomMember : IBufferElementData
{
    /// <summary>服务端分配的房间内临时成员身份。</summary>
    public long RoomPlayerId;

    /// <summary>服务端确认的准备状态。</summary>
    public bool IsReady;

    /// <summary>服务端确认的房主标记。</summary>
    public bool IsOwner;

    /// <summary>
    /// 当前客户端视角下的本地标记；由 ECS Bridge 比较 RoomPlayerId 后计算，不来自客户端请求。
    /// </summary>
    public bool IsLocal;
    public Unity.Collections.FixedString64Bytes CharacterId;
    public Unity.Collections.FixedString64Bytes WeaponId;
    public bool IsLoadoutReady;
    public Unity.Collections.FixedString64Bytes UserName;
}

/// <summary>当前房间成员已经获得的一把武器运行时数据。</summary>
public struct NetworkRoomWeapon : IBufferElementData
{
    public long RoomPlayerId;
    public Unity.Collections.FixedString64Bytes WeaponId;
    public int Level;
    public int AttackDamage;
    public float Cooldown;
    public float DetectionSize;
    public float BulletMoveSpeed;
    public float RotationSpeed;
    public float OrbitDistance;
    public int OrbitCount;
    public float AttackRange;
}

/// <summary>
/// ECS 房间成员缓冲区所属实体的状态。
/// 成员数量和房间 ID 是快照元数据，具体成员存放在同一实体的 NetworkRoomMember DynamicBuffer 中。
/// </summary>
public struct NetworkRoomMembersState : IComponentData
{
    /// <summary>这份成员列表所属的房间身份。</summary>
    public long RoomId;

    /// <summary>DynamicBuffer 中当前成员元素的数量。</summary>
    public int MemberCount;

    /// <summary>房间身份和成员列表都有效时为 true。</summary>
    public bool IsValid;
}
