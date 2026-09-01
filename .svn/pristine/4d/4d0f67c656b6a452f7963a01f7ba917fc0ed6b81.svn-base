using Fantasy.Entitas;

namespace Fantasy;

/// <summary>
/// 服务端移动模拟模块自己的运行状态。
/// 它属于当前 Gate Scene 的 Movement 模块，不属于房间注册表或某个玩家。
/// </summary>
public sealed class MovementSimulationState : Entity
{
    /// <summary>
    /// Movement 模块注册的重复定时器 ID。0 表示当前还没有启动移动循环。
    /// </summary>
    public long TimerId;

    /// <summary>
    /// 已经执行的服务端移动 Tick 序号。
    /// 它不是网络包序号，也不是客户端输入序号，而是服务端自己的游戏时钟。
    /// </summary>
    public long ServerTick;

    /// <summary>
    /// 最近一次输出低频 Movement 诊断的 Tick。
    /// 日志节流状态也放在 Movement 状态里，不污染房间实体。
    /// </summary>
    public long LastDiagnosticServerTick;
}
