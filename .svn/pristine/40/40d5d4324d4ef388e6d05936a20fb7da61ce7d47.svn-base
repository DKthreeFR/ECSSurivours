

#if FANTASY_UNITY
using Unity.Entities;
using Unity.Mathematics;

/// <summary>
/// 客户端与服务端约定的敌人类型值。
/// 这里只是协议映射，不是客户端的生成规则。
/// </summary>
public static class NetworkEnemyTypes
{
    public const int Normal = 1;
    public const int Ranged = 2;
    public const int Boss = 3;
}

/// <summary>网络层复制给 ECS 的一名敌人快照。</summary>
public struct NetworkEnemyState : IBufferElementData
{
    public long EnemyId;
    public int EnemyType;
    public float3 Position;
    public float RotationY;
    public int MaxHp;
    public int CurrentHp;
}

/// <summary>网络快照单例中的路径节点，EnemyId 用来关联所属敌人。</summary>
public struct NetworkEnemyPathNodeState : IBufferElementData
{
    public long EnemyId;
    public float3 Position;
}

/// <summary>远端敌人实体当前由服务端下发的剩余路径。</summary>
public struct NetworkEnemyPathNode : IBufferElementData
{
    public float3 Position;
}

/// <summary>服务端敌人投射物的 ECS 纯值快照。</summary>
public struct NetworkEnemyProjectileState : IBufferElementData
{
    public long ProjectileId;
    public long SourceEnemyId;
    public float3 Position;
    public float3 Velocity;
}

/// <summary>网络敌人快照 Buffer 的房间和 Tick 元数据。</summary>
public struct NetworkEnemySnapshotState : IComponentData
{
    public long RoomId;
    public long ServerTick;
    public bool IsValid;
}

/// <summary>
/// 标记一个由服务端快照创建的远端敌人。
/// 它只用于客户端生命周期识别，不代表服务端的 Enemy Entity。
/// </summary>
public struct NetworkEnemyTag : IComponentData
{
}

/// <summary>绑定远端 ECS 敌人与服务端 EnemyId。</summary>
public struct NetworkEnemyIdentity : IComponentData
{
    public long RoomId;
    public long EnemyId;
    public int EnemyType;
}

/// <summary>
/// 服务端同步给客户端的敌人生命值。
/// 它只表示权威快照的最新结果；当前 V1 还没有血条显示系统，先保留给调试和后续表现层使用。
/// </summary>
public struct NetworkEnemyHealth : IComponentData
{
    public int MaxHp;
    public int CurrentHp;
}

/// <summary>
/// 一名远端敌人在客户端用于显示插值的状态。
/// 服务端仍然决定 TargetPosition；这里仅保存两份权威快照之间的显示过渡数据。
/// </summary>
public struct NetworkEnemyInterpolationState : IComponentData
{
    /// <summary>当前插值区间的起点。</summary>
    public float3 FromPosition;

    /// <summary>最新服务端快照对应的目标位置。</summary>
    public float3 TargetPosition;

    /// <summary>当前插值区间的起始旋转。</summary>
    public quaternion FromRotation;

    /// <summary>最新服务端快照对应的目标旋转。</summary>
    public quaternion TargetRotation;

    /// <summary>目标位置所属的服务端 Tick，防止重复快照重置插值。</summary>
    public long TargetServerTick;

    /// <summary>当前区间已经经过的客户端显示时间。</summary>
    public float ElapsedSeconds;

    /// <summary>当前区间应持续的显示时间。</summary>
    public float DurationSeconds;

    /// <summary>是否已经收到第一份可用于插值的敌人快照。</summary>
    public bool IsInitialized;
}

/// <summary>
/// 网络敌人插值的客户端表现参数。
/// 服务端敌人模拟频率当前为 10Hz，因此一份快照通常间隔 0.1 秒。
/// </summary>
public static class NetworkEnemyInterpolationConstants
{
    /// <summary>服务端敌人快照的正常 Tick 间隔。</summary>
    public const float ServerTickIntervalSeconds = 1f / 10f;

    /// <summary>网络抖动时限制单段插值时长，避免敌人长时间慢慢滑行。</summary>
    public const float MaximumInterpolationDurationSeconds = 0.2f;
}
#endif
