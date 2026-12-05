#if FANTASY_UNITY
using Unity.Entities;
using Unity.Mathematics;

/// <summary>客户端显示服务端复活倒计时所需的固定 Tick 频率。</summary>
public static class NetworkRespawnConstants
{
    public const int TickRate = 30;
}

/// <summary>
/// ECS 中一名房间成员的服务端权威位置快照。
/// 这是 FantasyNetworkManager 收到网络消息后复制出的纯值数据；它不保存 Session、
/// 对象池消息或服务端 Entity，因此 ECS 系统可以安全读取。
/// </summary>
public struct NetworkPlayerPosition : IBufferElementData
{
    /// <summary>这条位置所属的临时房间成员 ID。</summary>
    public long RoomPlayerId;

    /// <summary>服务端在对应 ServerTick 确认的位置。</summary>
    public float3 Position;

    /// <summary>
    /// 服务端已经处理到的该玩家客户端输入序号。
    /// 本阶段远端同步不使用它；后续本地预测校正会用本地玩家对应的值确认输入。
    /// </summary>
    public long LastProcessedInputTick;

    /// <summary>服务端权威最大生命值。</summary>
    public int MaxHp;

    /// <summary>服务端权威当前生命值。</summary>
    public int CurrentHp;

    /// <summary>服务端是否标记该玩家死亡。</summary>
    public bool IsDead;

    /// <summary>服务端复活倒计时剩余的固定 Tick；存活时为 0。</summary>
    public int RespawnTicksRemaining;

    /// <summary>服务端权威的本局金币。</summary>
    public int Gold;

    /// <summary>服务端权威经验值。</summary>
    public float Experience;

    /// <summary>服务端当前待选择的升级次数。</summary>
    public int PendingUpgradeSelections;
    public int Level;
    public float NextLevelExperience;

    /// <summary>服务端权威的掉落物吸附半径。</summary>
    public float PickupRange;

    /// <summary>服务端权威的掉落物吸附速度。</summary>
    public float PickupSpeed;

    /// <summary>服务端权威的当前移动速度。</summary>
    public float MoveSpeed;
}

/// <summary>
/// 保存位置 DynamicBuffer 的快照元数据。
/// 它与 NetworkPlayerPosition Buffer 挂在同一个 ECS 数据实体上。
/// </summary>
public struct NetworkPlayerPositionState : IComponentData
{
    /// <summary>当前快照所属的服务端房间。</summary>
    public long RoomId;

    /// <summary>生成该快照的服务端固定 Tick。</summary>
    public long ServerTick;

    /// <summary>当前 Buffer 中存在可应用的位置快照时为 true。</summary>
    public bool IsValid;
}
/// <summary>多个同步系统共用同一份房间玩家快照的查找规则。</summary>
public static class NetworkPlayerSnapshotUtility
{
    public static bool TryFind(DynamicBuffer<NetworkPlayerPosition> snapshots,
        long roomPlayerId, out NetworkPlayerPosition result)
    {
        foreach (var snapshot in snapshots)
        {
            if (snapshot.RoomPlayerId != roomPlayerId) continue;
            result = snapshot;
            return true;
        }
        result = default;
        return false;
    }
}
#endif
