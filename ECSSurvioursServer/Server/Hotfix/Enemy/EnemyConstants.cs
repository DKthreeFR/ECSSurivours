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

    public const long TickIntervalMilliseconds = 1000 / TickRate;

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

    /// <summary>
    /// 最后一波是否循环。当前 V1 关闭循环，让完成 Boss 波可以进入明确的胜利状态。
    /// 后续接入 Luban 后，这个值和每波规则都应改由服务端配置表提供。
    /// </summary>
    public static readonly bool RepeatLastWave = false;

    /// <summary>
    /// 当前 V1 的服务端波次目录。
    /// 它参考单机 EnemyWaveConfigSO 的字段；联机时由服务端决定，客户端不能覆盖。
    /// </summary>
    public static readonly EnemyWaveRule[] Waves =
    {
        // 每波的普通敌人从 Options 按权重随机选择；Boss 单独由 BossCount 控制。
        new(
            Options: new[] { new EnemySpawnOption(EnemyTypes.Normal, Weight: 10) },
            EnemyCount: 3000,
            BossType: EnemyTypes.Boss,
            BossCount: 0,
            SpawnInterval: 0.01f,
            WaveClearDelay: 0f,
            WaveDuration: 60f,
            SpawnDistance: 20f,
            MaxAliveEnemies: 10000),
        new(
            Options: new[] { new EnemySpawnOption(EnemyTypes.Ranged, Weight: 10),new EnemySpawnOption(EnemyTypes.Normal,Weight:10) },
            EnemyCount: 2500,
            BossType: EnemyTypes.Boss,
            BossCount: 0,
            SpawnInterval: 0.01f,
            WaveClearDelay: 0f,
            WaveDuration: 60f,
            SpawnDistance: 20f,
            MaxAliveEnemies: 10000),
        new(
            Options: Array.Empty<EnemySpawnOption>(),
            EnemyCount: 0,
            BossType: EnemyTypes.Boss,
            BossCount: 1,
            SpawnInterval: 0.8f,
            WaveClearDelay: 0f,
            WaveDuration: 200f,
            SpawnDistance: 20f,
            MaxAliveEnemies: 50),
    };
}

/// <summary>服务端一波普通敌人的候选类型和生成权重。</summary>
public readonly record struct EnemySpawnOption(int Type, int Weight);

/// <summary>服务端一波敌人的完整生成规则，对应 Unity EnemyWaveConfigSO 的单波次字段。</summary>
public readonly record struct EnemyWaveRule(
    EnemySpawnOption[] Options,
    int EnemyCount,
    int BossType,
    int BossCount,
    float SpawnInterval,
    float WaveClearDelay,
    float WaveDuration,
    float SpawnDistance,
    int MaxAliveEnemies);
