#if FANTASY_UNITY
using System;
using System.Collections.Generic;

/// <summary>
/// 客户端从服务端复制的一名敌人纯值快照。
/// 这里不保存 Fantasy 消息对象、Session 或 ECS Entity，避免对象池消息回收后引用失效。
/// </summary>
public sealed class NetworkEnemySnapshot
{
    public NetworkEnemySnapshot(long enemyId, int enemyType,
        float positionX, float positionY, float positionZ, float rotationY, int maxHp, int currentHp,
        IReadOnlyList<NetworkEnemyPathNodeSnapshot>? path)
    {
        EnemyId = enemyId;
        EnemyType = enemyType;
        PositionX = positionX;
        PositionY = positionY;
        PositionZ = positionZ;
        RotationY = rotationY;
        MaxHp = maxHp;
        CurrentHp = currentHp;
        Path = path ?? Array.Empty<NetworkEnemyPathNodeSnapshot>();
    }

    /// <summary>服务端生成的本局敌人 ID。</summary>
    public long EnemyId { get; }

    /// <summary>客户端选择 ECS 敌人预制体的类型值。</summary>
    public int EnemyType { get; }

    public float PositionX { get; }
    public float PositionY { get; }
    public float PositionZ { get; }
    public float RotationY { get; }

    /// <summary>服务端权威最大生命值。</summary>
    public int MaxHp { get; }

    /// <summary>服务端权威当前生命值。</summary>
    public int CurrentHp { get; }

    /// <summary>服务端当前剩余的 A* 路径节点，只用于客户端预测轨迹显示。</summary>
    public IReadOnlyList<NetworkEnemyPathNodeSnapshot> Path { get; }
}

/// <summary>客户端保存的一枚服务端 A* 路径节点。</summary>
public readonly struct NetworkEnemyPathNodeSnapshot
{
    public NetworkEnemyPathNodeSnapshot(float x, float y, float z)
    {
        PositionX = x;
        PositionY = y;
        PositionZ = z;
    }

    public float PositionX { get; }
    public float PositionY { get; }
    public float PositionZ { get; }
}

/// <summary>
/// 客户端从服务端复制的一枚敌人投射物纯值快照。
/// 它只描述显示所需数据，不保存 Fantasy 消息对象或 ECS Entity。
/// </summary>
public sealed class NetworkEnemyProjectileSnapshot
{
    public NetworkEnemyProjectileSnapshot(long projectileId, long sourceEnemyId,
        float positionX, float positionY, float positionZ, float velocityX, float velocityZ)
    {
        ProjectileId = projectileId;
        SourceEnemyId = sourceEnemyId;
        PositionX = positionX;
        PositionY = positionY;
        PositionZ = positionZ;
        VelocityX = velocityX;
        VelocityZ = velocityZ;
    }

    public long ProjectileId { get; }
    public long SourceEnemyId { get; }
    public float PositionX { get; }
    public float PositionY { get; }
    public float PositionZ { get; }
    public float VelocityX { get; }
    public float VelocityZ { get; }
}
#endif
