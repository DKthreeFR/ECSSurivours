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
    /// 一个固定 Tick 对应的时间间隔，单位为毫秒。
    /// 1000 毫秒 / 30 次约等于 33 毫秒；服务端用它判断累计时间是否足够执行下一 Tick。
    /// </summary>
    public const long TickIntervalMilliseconds = 1000 / TickRate;

    /// <summary>
    /// 一个固定 Tick 对应的秒数，用于计算位移。
    /// 速度的单位是“单位/秒”，所以计算位移时必须乘以这个时间长度。
    /// </summary>
    public const float TickDeltaTime = 1f / TickRate;

    /// <summary>
    /// V1 玩家移动速度，单位为世界单位/秒。
    /// 这只是服务端当前的测试参数，正式项目中可以改成角色配置或服务端权威属性。
    /// </summary>
    public const float PlayerMoveSpeed = 5f;

}
