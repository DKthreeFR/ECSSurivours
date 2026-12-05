using Fantasy.Entitas;

namespace Fantasy;

/// <summary>
/// 一个等待开始或进行中的联机房间。
/// 本类的 Id 由 Fantasy 的服务端实体 ID 工厂生成，并作为协议中返回给客户端的 RoomId。
/// </summary>
public sealed class Room : Entity
{
    /// <summary>等待成员准备的房间状态值。</summary>
    public const int WaitingState = 0;

    /// <summary>成员选择角色和武器的房间状态值。</summary>
    public const int SelectingState = 1;

    /// <summary>房间已经开始游戏的状态值。</summary>
    public const int PlayingState = 2;

    /// <summary>对局仍在进行，服务端允许移动、敌人模拟和波次推进。</summary>
    public const int WavePlayingState = 0;

    /// <summary>最后一波已完成，服务端停止本房间的玩法模拟。</summary>
    public const int WaveVictoryState = 1;

    /// <summary>所有成员同时死亡，服务端停止本房间的玩法模拟。</summary>
    public const int WaveDefeatState = 2;

    /// <summary>
    /// 服务端保存的房间阶段。它和协议中的 RoomState 对应，是开始游戏后仍能保持状态的权威字段。
    /// </summary>
    public int State = WaitingState;

    /// <summary>
    /// 大厅中显示的房间名称，已由服务端创建请求处理器完成基础校验与规范化。
    /// </summary>
    public string Name = string.Empty;

    /// <summary>
    /// 服务端确认的最大成员数。V1 固定为 2，不能直接相信客户端请求值。
    /// </summary>
    public int MaxPlayerCount;

    /// <summary>
    /// 房主的 RoomPlayerId。房主创建房间，因此在 V1 中也是第一个加入 Members 的成员 ID。
    /// </summary>
    public long OwnerRoomPlayerId;

    /// <summary>
    /// 以 RoomPlayerId 查找房间成员。RoomPlayer 的 Id 当前复用为协议中的临时 RoomPlayerId。
    /// </summary>
    public readonly Dictionary<long, RoomPlayer> Members = new();

    /// <summary>
    /// 当前对局中由服务端生成的敌人。
    /// 字典键是服务端 Enemy Entity 的 Id，也是广播给客户端的 EnemyId。
    /// </summary>
    public readonly Dictionary<long, Enemy> Enemies = new();

    /// <summary>等待下一份敌人快照广播的权威击杀事件。</summary>
    public readonly List<long> PendingKilledEnemyIds = new();

    /// <summary>服务端敌人子弹，只用于权威飞行与命中计算。</summary>
    public readonly Dictionary<long, EnemyProjectile> EnemyProjectiles = new();

    /// <summary>本 Tick 已确认的敌人受伤总量，按目标累计，在统一结算阶段清空。</summary>
    public readonly Dictionary<long, int> PendingEnemyDamage = new();

    /// <summary>本 Tick 已确认的玩家受伤总量，近战和投射物共用同一缓冲。</summary>
    public readonly Dictionary<long, int> PendingPlayerDamage = new();

    /// <summary>命中校验保留的逐次表现数据；与实际伤害缓冲一同清空。</summary>
    public readonly List<RoomDamageNumber> PendingDamageNumbers = new();
    public readonly HashSet<long> ResolvedDamageNumberTargets = new();

    /// <summary>当前房间仍存在、等待玩家拾取的服务端掉落物。</summary>
    public readonly Dictionary<long, LootDrop> LootDrops = new();

    /// <summary>当前服务端波次配置索引。</summary>
    public int EnemyWaveIndex;

    /// <summary>当前波次还没有生成的敌人数。</summary>
    public int RemainingEnemiesToSpawn;

    /// <summary>当前波次还没有生成的 Boss 数量。</summary>
    public int RemainingBossesToSpawn;

    /// <summary>距离下一只敌人生成还剩的秒数。</summary>
    public float EnemySpawnTimer;

    /// <summary>当前房间敌人随机数状态，服务端独占。</summary>
    public uint EnemyRandomState;

    /// <summary>当前房间的权威对局结果。它独立于 Room.State，避免结束后误触发场景切换。</summary>
    public int WaveState = WavePlayingState;

    /// <summary>当前波次已经经过的秒数；本阶段服务端配置为 0 表示不限制波次时长。</summary>
    public float EnemyWaveElapsedTime;

    /// <summary>清空本波敌人后，距离服务端切换下一波已经等待的秒数。</summary>
    public float EnemyWaveClearTimer;

    /// <summary>
    /// 提前击杀完本波敌人后，距离打开属性/商店结算已经等待的秒数。
    /// 它和 EnemyWaveClearTimer 分开，避免结算前的 2 秒与商店完成后的切波等待混在一起。
    /// </summary>
    public float WaveSettlementDelayTimer;

    /// <summary>当前波次是否已经结束，可能正在等待清场后的下一波切换。</summary>
    public bool IsWaveEnded;

    /// <summary>0=没有玩家等待属性选择，1=至少一名成员仍在等待自己的属性选择。</summary>
    public int UpgradePhase;

    /// <summary>当前属性结算属于哪一波，避免旧消息重复应用到新波次。</summary>
    public int UpgradeWaveNumber;

    /// <summary>0=所有成员完成结算，1=至少一名成员仍在等待自己的商店继续。</summary>
    public int ShopPhase;

    /// <summary>当前商店属于哪一波，避免旧消息重复打开商店。</summary>
    public int ShopWaveNumber;

}

/// <summary>纯值表现记录；不持有可能已被回收的敌人或网络消息。</summary>
public readonly record struct RoomDamageNumber(
    long PlayerId, long EnemyId, long HitSequence, int Damage, float X, float Y, float Z);
