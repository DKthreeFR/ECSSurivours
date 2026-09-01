#if FANTASY_UNITY

/// <summary>
/// 客户端显示网络玩家模型时使用的临时表现常量。
/// 它不属于服务端模拟规则，只解决“服务端平面坐标”与“Unity 模型中心坐标”的转换。
/// </summary>
public static class NetworkPlayerPresentationConstants
{
    /// <summary>
    /// Player.prefab 根节点中心距地面的高度。
    /// 当前服务端仅模拟地面 X/Z，快照中的 PositionY 为地面高度 0；
    /// 远端模型显示时必须补回这段高度，才不会有一半埋入地面。
    /// </summary>
    public const float PlayerCenterHeightAboveGround = 1.02f;
}
#endif
