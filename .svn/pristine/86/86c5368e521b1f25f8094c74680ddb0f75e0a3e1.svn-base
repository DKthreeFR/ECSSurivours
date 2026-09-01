#if FANTASY_UNITY
using Unity.Entities;
using Unity.Mathematics;

/// <summary>
/// 一名远端玩家在客户端用于显示位置插值的私有状态。
/// 它不改变服务端权威位置，只保存“上一份快照”和“下一份快照”，
/// 让渲染帧能够在两者之间连续显示。
/// </summary>
public struct NetworkRemotePlayerInterpolationState : IComponentData
{
    /// <summary>本次插值的起点，即上一份已确认服务端快照的位置。</summary>
    public float3 FromPosition;

    /// <summary>本次插值的终点，即最新服务端快照的位置。</summary>
    public float3 TargetPosition;

    /// <summary>
    /// 本次旋转插值的起点。
    /// 它与 <see cref="FromPosition"/> 属于同一段服务端快照区间，
    /// 因此远端玩家的位置和朝向会以相同的显示节奏过渡。
    /// </summary>
    public quaternion FromRotation;

    /// <summary>
    /// 本次旋转插值的终点。
    /// 当前版本由相邻两份服务端位置快照的 X/Z 位移推导；
    /// 后续若出现独立瞄准或攻击朝向，应改为使用协议中服务端权威的朝向字段。
    /// </summary>
    public quaternion TargetRotation;

    /// <summary>
    /// 是否已经拥有一组可用于显示的旋转目标。
    /// 第一份位置快照本身没有上一份位置，无法推导移动方向，
    /// 所以先保留预制体的初始朝向，等下一份发生位移的快照再更新目标。
    /// </summary>
    public bool HasRotationTarget;

    /// <summary>当前 TargetPosition 所属的服务端 Tick，用于忽略重复读取的同一份快照。</summary>
    public long TargetServerTick;

    /// <summary>从起点向终点已经经过的客户端显示时间。</summary>
    public float ElapsedSeconds;

    /// <summary>本次插值应覆盖的显示时间，通常等于相邻两个服务端 Tick 的时间差。</summary>
    public float DurationSeconds;

    /// <summary>收到第一份可用位置快照后为 true。</summary>
    public bool IsInitialized;
}

/// <summary>
/// 远端位置插值的客户端显示参数。
/// 它们是渲染策略，不是服务器权威移动规则；两端服务端仍以 30Hz 进行模拟。
/// </summary>
public static class NetworkRemotePlayerInterpolationConstants
{
    /// <summary>当前服务端固定 Tick 为 30Hz，因此相邻快照正常相隔约 1/30 秒。</summary>
    public const float ServerTickIntervalSeconds = 1f / 30f;

    /// <summary>网络抖动或丢包造成 Tick 跨度变大时，限制单段插值时间，避免远端长时间缓慢滑行。</summary>
    public const float MaximumInterpolationDurationSeconds = 0.2f;
}
#endif
