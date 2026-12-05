using Fantasy.Entitas;

namespace Fantasy;

/// <summary>
/// 服务端移动模拟模块自己的运行状态。
/// 它属于当前 Gate Scene 的 Movement 模块，不属于房间注册表或某个玩家。
/// </summary>
public sealed class MovementSimulationState : Entity
{
    /// <summary>
    /// Movement 模块当前注册的一次性唤醒定时器 ID。0 表示当前还没有启动移动循环。
    /// </summary>
    public long TimerId;

    /// <summary>
    /// 已经执行的服务端移动 Tick 序号。
    /// 它不是网络包序号，也不是客户端输入序号，而是服务端自己的游戏时钟。
    /// </summary>
    public long ServerTick;

    /// <summary>
    /// 最近一次由 Fantasy 定时器唤醒时的单调时间戳。它只用于计算真实经过时间，
    /// 不参与网络同步，也不受系统时钟校准影响。
    /// </summary>
    public long LastTimerTimestamp;

    /// <summary>
    /// 尚未换算成固定 Tick 的真实经过秒数。
    /// 当某次模拟（例如敌人寻路）超过 33ms 时，下一次定时器会从这里补齐逻辑 Tick，
    /// 避免波次时钟和权威模拟被回调耗时拖慢。
    /// </summary>
    public double PendingSimulationSeconds;

    /// <summary>
    /// 最近一次输出低频 Movement 诊断的 Tick。
    /// 日志节流状态也放在 Movement 状态里，不污染房间实体。
    /// </summary>
    public long LastDiagnosticServerTick;
}
