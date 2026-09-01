#if FANTASY_UNITY
using Unity.Entities;

/// <summary>
/// 客户端从服务端 Wave 消息复制出的托管纯值快照。
/// 它不持有 Fantasy 的对象池消息，因此可以安全保存在跨场景的网络管理器中。
/// </summary>
public sealed class NetworkWaveSnapshot
{
    public long RoomId { get; }
    public long ServerTick { get; }
    public int WaveState { get; }
    public int CurrentWaveNumber { get; }
    public int RemainingEnemies { get; }
    public int RemainingSeconds { get; }
    public bool IsWaveEnded { get; }
    public bool HasBoss { get; }

    public NetworkWaveSnapshot(long roomId, long serverTick, int waveState,
        int currentWaveNumber, int remainingEnemies, int remainingSeconds,
        bool isWaveEnded, bool hasBoss)
    {
        RoomId = roomId;
        ServerTick = serverTick;
        WaveState = waveState;
        CurrentWaveNumber = currentWaveNumber;
        RemainingEnemies = remainingEnemies;
        RemainingSeconds = remainingSeconds;
        IsWaveEnded = isWaveEnded;
        HasBoss = hasBoss;
    }
}

/// <summary>
/// ECS 和 UI 可读取的服务端 Wave 状态。
/// 0=进行中，1=胜利，2=失败；数值与服务端 Room 的 WaveState 常量和协议字段一致。
/// </summary>
public struct NetworkWaveState : IComponentData
{
    public long RoomId;
    public long ServerTick;
    public int WaveState;
    public int CurrentWaveNumber;
    public int RemainingEnemies;
    public int RemainingSeconds;
    public bool IsWaveEnded;
    public bool HasBoss;
    public bool IsValid;
}
#endif
