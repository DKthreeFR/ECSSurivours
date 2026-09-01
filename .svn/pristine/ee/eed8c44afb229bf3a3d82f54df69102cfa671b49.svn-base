#if FANTASY_UNITY
using Unity.Entities;
using Unity.Mathematics;

/// <summary>
/// Bridge 从 FantasyNetworkManager 复制到 ECS 的本地预测输入元素。
/// 每个元素代表一条尚未被服务端确认的输入样本，供本地回滚后重放。
/// </summary>
public struct NetworkLocalInput : IBufferElementData
{
    /// <summary>客户端分配的输入序号。</summary>
    public long InputTick;

    /// <summary>输入的 X/Z 世界方向。</summary>
    public float2 MoveDirection;
}

/// <summary>
/// 本地预测系统使用的纯 ECS 状态。
/// Bridge 负责写入最新网络数据，PredictionSystem 负责写入最后应用的服务器 Tick，
/// 两者共享同一个数据实体但各自只修改自己的字段。
/// </summary>
public struct NetworkLocalPlayerPredictionState : IComponentData
{
    /// <summary>当前数据属于哪个房间。</summary>
    public long RoomId;

    /// <summary>当前服务端位置快照的 Tick。</summary>
    public long ServerTick;

    /// <summary>服务端确认到的本地输入序号。</summary>
    public long LastConfirmedInputTick;

    /// <summary>预测数据有效时为 true。</summary>
    public bool IsValid;

    /// <summary>本地预测系统已经应用过的服务端 Tick，避免同一快照每帧重复回滚。</summary>
    public long LastAppliedServerTick;

    /// <summary>下一次允许输出校正诊断日志的 ECS 时间。</summary>
    public double NextDiagnosticTime;
}

/// <summary>
/// 客户端预测重放必须与服务端当前移动模型使用相同的基础参数。
/// 这些值只用于本地表现重放，不是客户端可以用来改变服务端规则的配置入口。
/// </summary>
public static class NetworkLocalPlayerPredictionConstants
{
    /// <summary>必须与服务端 MovementConstants.PlayerMoveSpeed 一致。</summary>
    public const float PlayerMoveSpeed = 5f;

    /// <summary>必须与服务端固定 Tick 的时间步长一致。</summary>
    public const float TickDeltaTime = 1f / 30f;

    /// <summary>
    /// 小于该 X/Z 误差时不回滚，避免浮点误差和网络延迟造成抖动。
    /// 误差比较的是“服务端位置重放未确认输入后的目标位置”，不是服务端原始位置。
    /// </summary>
    public const float CorrectionThreshold = 0.1f;

    /// <summary>
    /// 位置确实偏差较大时，每秒向校正目标靠拢的平滑强度。
    /// 数值越大，纠正越快；它只影响本地画面，不改变服务端权威移动。
    /// </summary>
    public const float CorrectionSmoothingSharpness = 12f;
}
#endif
