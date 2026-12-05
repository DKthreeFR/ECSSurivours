using Fantasy.Entitas;

namespace Fantasy;

/// <summary>
/// Enemy 模块在 Gate Scene 上保存的统一时钟消费状态。
/// 它和房间/敌人实体分开，表示“整个 Scene 的敌人生成循环”而不是某一个敌人。
/// </summary>
public sealed class EnemySimulationState : Entity
{
    /// <summary>
    /// 最近一次执行敌人模拟时的全局服务端 Tick。
    /// 敌人按 10Hz 分频执行，因此该值通常是统一 30Hz 时钟中的 3、6、9……
    /// </summary>
    public long ServerTick;

    /// <summary>是否已经打印过本轮导航模式，避免服务端日志重复刷屏。</summary>
    public bool NavigationModeLogged;
}
