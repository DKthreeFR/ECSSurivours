namespace Fantasy;

/// <summary>
/// V1 服务端移动模拟使用的固定参数。
/// 这些参数集中放在 Movement 模块，避免散落在 Handler 和模拟系统中。
/// </summary>
public static class MovementConstants
{
    /// <summary>
    /// 服务端模拟频率。
    /// 30 Hz 的意思是：理想情况下每秒推进 30 个移动 Tick，而不是每秒接收 30 个网络包。
    /// </summary>
    public const int TickRate = 30;

    /// <summary>
    /// 一个固定 Tick 对应的秒数，用于计算位移。
    /// 速度的单位是“单位/秒”，所以计算位移时必须乘以这个时间长度。
    /// </summary>
    public const float TickDeltaTime = 1f / TickRate;

    /// <summary>
    /// 单次 Fantasy Timer 回调最多补跑的固定 Tick 数。
    /// 保留尚未执行的累计时间到下一次回调，避免单次负载尖峰把网络线程长时间占满；
    /// 取 3 还能保证每轮补跑至多推进一次 10Hz 的敌人分频更新。
    /// </summary>
    public const int MaxCatchUpTicksPerTimerCallback = 3;

    /// <summary>
    /// 玩家开局的基础移动速度，单位为世界单位/秒。
    /// 对局中实际位移始终读取 RoomPlayer.MoveSpeed；该字段是可被商店/升级修改的服务端权威属性。
    /// </summary>
    public const float PlayerMoveSpeed = 5f;

}
