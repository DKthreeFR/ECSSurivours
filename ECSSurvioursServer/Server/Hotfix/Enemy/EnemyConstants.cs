namespace Fantasy;

/// <summary>
/// Enemy 模块当前 V1 的服务端配置。
/// 这些值暂时手动对应 Unity 的 EnemyWaveConfigSO；联机时由服务端决定，客户端不能覆盖。
/// </summary>
public static class EnemyConstants
{
    /// <summary>是否使用服务端 A*；关闭时使用原来的直线追踪。</summary>
    public static readonly bool UseAStar = true;

    /// <summary>A* 路径重算间隔。目标格变化时会立即重算。</summary>
    public const float AStarRepathInterval = 0.5f;

    /// <summary>单次寻路最多搜索的节点数，避免异常地图占满服务端 Tick。</summary>
    public const int AStarMaxSearchNodes = 100000;

    /// <summary>距离路径节点小于此值时切换到下一个节点。</summary>
    public const float AStarWaypointArrivalDistance = 0.15f;

    /// <summary>每个敌人最多同步的预测节点数，避免路径过长增加快照体积。</summary>
    public const int AStarMaxBroadcastPathNodes = 64;

    /// <summary>敌人生成/广播循环频率。10 Hz 足够支撑本阶段的生成验证。</summary>
    public const int TickRate = 10;

    /// <summary>固定 Tick 的秒数，移动和生成计时统一使用这一份换算结果。</summary>
    public const float TickIntervalSeconds = 1f / TickRate;

    /// <summary>敌人服务端移动速度，单位为世界单位/秒。</summary>
    public const float MoveSpeed = 3f;

    /// <summary>
    /// 远程敌人的保持距离。
    /// 当前对应 YuanChengEnemy.prefab 的 StoppingDistance=5；普通敌人和 Boss 不使用此值。
    /// </summary>
    public const float RangedStoppingDistance = 5f;

    public const float NormalContactDamage = 2f;
    public const float NormalContactCooldown = 1f;
    public const float RangedAttackDamage = 2f;
    public const float RangedAttackRange = 10f;
    public const float RangedAttackCooldown = 1.5f;
    public const float RangedProjectileSpeed = 8f;
    public const float RangedProjectileLifetime = 8f;
    public const float BossContactDamage = 30f;
    public const float BossContactCooldown = 1f;
    public const float BossBarrageDamage = 2f;
    public const float BossBarrageCooldown = 3f;
    public const int BossBarrageBulletCount = 8;
    public const float BossProjectileSpeed = 8f;
    public const float BossProjectileLifetime = 8f;

    /// <summary>
    /// 敌人服务端分离半径。当前 Enemy.prefab 的胶囊半径约为 0.5，
    /// 服务端没有 Unity Physics，因此用水平圆形占位近似碰撞范围。
    /// </summary>
    public const float EnemyCollisionRadius = 0.5f;

    /// <summary>玩家服务端分离半径，当前与玩家胶囊半径约 0.5 对应。</summary>
    public const float PlayerCollisionRadius = 0.5f;

    /// <summary>敌人与玩家中心之间允许的最小水平距离。</summary>
    public const float EnemyPlayerSeparationDistance = EnemyCollisionRadius + PlayerCollisionRadius;

    /// <summary>两个敌人中心之间允许的最小水平距离。</summary>
    public const float EnemyEnemySeparationDistance = EnemyCollisionRadius * 2f;

    /// <summary>普通敌人的最大生命值。</summary>
    public const int NormalMaxHp = 10;

    /// <summary>远程敌人的最大生命值。</summary>
    public const int RangedMaxHp = 70;

    /// <summary>Boss 的最大生命值。</summary>
    public const int BossMaxHp = 10000;

    /// <summary>根据服务端敌人类型返回最大生命值。</summary>
    public static int GetMaxHp(int enemyType)
    {
        return enemyType switch
        {
            EnemyTypes.Ranged => RangedMaxHp,
            EnemyTypes.Boss => BossMaxHp,
            _ => NormalMaxHp
        };
    }

    /// <summary>敌人被提前清空后，打开属性/商店结算前的展示等待秒数。</summary>
    public const float WaveSettlementDelay = 2f;
    //就是这样

}
