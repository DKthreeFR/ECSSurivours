#if FANTASY_UNITY

using Unity.Mathematics;

/// <summary>
/// 网络敌人在 Unity 中显示时使用的表现参数。
/// 服务端保存的是敌人脚底所在的地面坐标，Unity 预制体根节点位于模型中心，
/// 因此客户端显示时需要把模型中心抬到地面之上。
/// </summary>
public static class NetworkEnemyPresentationConstants
{
    /// <summary>
    /// Enemy.prefab、YuanChengEnemy.prefab 和 BossOneEnemy.prefab 当前使用的中心高度。
    /// 该值与远端玩家显示使用的 PlayerCenterHeightAboveGround 一致。
    /// </summary>
    public const float CenterHeightAboveGround = 1.02f;

    /// <summary>
    /// 把服务端的脚底坐标转换成 Unity 模型根节点的显示坐标。
    /// 网络快照本身不修改，避免影响服务端位置计算和后续插值。
    /// </summary>
    public static float3 ToPresentationPosition(float3 serverPosition)
    {
        serverPosition.y += CenterHeightAboveGround;
        return serverPosition;
    }
}
#endif
