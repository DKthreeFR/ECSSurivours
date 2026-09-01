using Fantasy.Entitas;

namespace Fantasy;

/// <summary>
/// Enemy 模块在 Gate Scene 上保存的定时器状态。
/// 它和房间/敌人实体分开，表示“整个 Scene 的敌人生成循环”而不是某一个敌人。
/// </summary>
public sealed class EnemySimulationState : Entity
{
    /// <summary>Enemy 模块重复定时器 ID，0 表示当前未启动。</summary>
    public long TimerId;

    /// <summary>敌人快照使用的递增服务端 Tick。</summary>
    public long ServerTick;

    /// <summary>是否已经打印过本轮导航模式，避免服务端日志重复刷屏。</summary>
    public bool NavigationModeLogged;
}
