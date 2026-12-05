#if FANTASY_UNITY
/// <summary>
/// Unity 客户端保存的一名玩家位置快照。
/// 这是从 Fantasy 对象池消息复制出来的普通 C# 数据，不持有 Session 或 Entity 引用。
/// </summary>
public sealed class NetworkPlayerPositionSnapshot
{
    /// <summary>构造一份可跨帧保存的玩家位置数据。</summary>
    public NetworkPlayerPositionSnapshot(long roomPlayerId, float positionX, float positionY,
        float positionZ, long lastProcessedInputTick, int maxHp, int currentHp, bool isDead,
        int respawnTicksRemaining, int gold, float experience, int pendingUpgradeSelections,
        int level, float nextLevelExperience, float pickupRange, float pickupSpeed, float moveSpeed)
    {
        RoomPlayerId = roomPlayerId;
        PositionX = positionX;
        PositionY = positionY;
        PositionZ = positionZ;
        LastProcessedInputTick = lastProcessedInputTick;
        MaxHp = maxHp;
        CurrentHp = currentHp;
        IsDead = isDead;
        RespawnTicksRemaining = respawnTicksRemaining;
        Gold = gold;
        Experience = experience;
        PendingUpgradeSelections = pendingUpgradeSelections;
        Level = level;
        NextLevelExperience = nextLevelExperience;
        PickupRange = pickupRange;
        PickupSpeed = pickupSpeed;
        MoveSpeed = moveSpeed;
    }

    /// <summary>房间内临时成员 ID。</summary>
    public long RoomPlayerId { get; }

    /// <summary>服务端权威位置 X。</summary>
    public float PositionX { get; }

    /// <summary>服务端权威位置 Y。</summary>
    public float PositionY { get; }

    /// <summary>服务端权威位置 Z。</summary>
    public float PositionZ { get; }

    /// <summary>服务端已经处理到的客户端输入序号。</summary>
    public long LastProcessedInputTick { get; }

    public int MaxHp { get; }
    public int CurrentHp { get; }
    public bool IsDead { get; }

    /// <summary>服务端复活倒计时剩余固定 Tick。</summary>
    public int RespawnTicksRemaining { get; }

    /// <summary>服务端权威的本局金币。</summary>
    public int Gold { get; }
    public float Experience { get; }
    public int PendingUpgradeSelections { get; }
    public int Level { get; }
    public float NextLevelExperience { get; }

    /// <summary>服务端权威的掉落物吸附半径。</summary>
    public float PickupRange { get; }

    /// <summary>服务端权威的掉落物吸附速度。</summary>
    public float PickupSpeed { get; }

    /// <summary>服务端权威的当前移动速度。</summary>
    public float MoveSpeed { get; }
}
#endif
