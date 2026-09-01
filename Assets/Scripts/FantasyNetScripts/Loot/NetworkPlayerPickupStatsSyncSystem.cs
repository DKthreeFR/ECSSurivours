#if FANTASY_UNITY
using Unity.Entities;
using Unity.Mathematics;
using Unity.Scenes;

/// <summary>
/// 将位置快照中的服务端拾取属性写回本地和远端玩家实体。
/// 位置快照是当前项目已有的高频权威同步入口，因此不需要再增加一条网络消息。
/// </summary>
[UpdateInGroup(typeof(SceneSystemGroup), OrderLast = true)]
public partial struct NetworkPlayerPickupStatsSyncSystem : ISystem
{
    /// <summary>等待网络桥接创建玩家位置快照容器。</summary>
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<NetworkPlayerPositionState>();
    }

    /// <summary>按 RoomPlayerId 更新每个网络玩家的吸附半径和吸附速度。</summary>
    public void OnUpdate(ref SystemState state)
    {
        if (!SystemAPI.TryGetSingletonEntity<NetworkPlayerPositionState>(out var snapshotEntity))
        {
            return;
        }

        var entityManager = state.EntityManager;
        var snapshotState = entityManager.GetComponentData<NetworkPlayerPositionState>(snapshotEntity);
        if (!snapshotState.IsValid || !entityManager.HasBuffer<NetworkPlayerPosition>(snapshotEntity))
        {
            return;
        }

        var snapshots = entityManager.GetBuffer<NetworkPlayerPosition>(snapshotEntity);
        foreach (var (pickup, identity) in
                 SystemAPI.Query<RefRW<PlayerExpPickInfo>, RefRO<NetworkRoomPlayer>>())
        {
            var player = identity.ValueRO;
            if (!player.IsValid || player.RoomId != snapshotState.RoomId ||
                !TryFind(snapshots, player.RoomPlayerId, out var snapshot))
            {
                continue;
            }

            // PickupRange 在现有联机规则中表示“开始吸附”的范围。
            // PickupRadius 仍保留单机预制体的最终拾取半径；真正是否领取奖励，
            // 仍由本地拾取发送器和服务端最终校验共同决定。
            pickup.ValueRW.AttractionRadius = math.max(0f, snapshot.PickupRange);
            pickup.ValueRW.AttractionSpeed = math.max(0f, snapshot.PickupSpeed);
        }
    }

    /// <summary>在同一份房间位置快照中查找指定成员。</summary>
    private static bool TryFind(DynamicBuffer<NetworkPlayerPosition> snapshots,
        long roomPlayerId, out NetworkPlayerPosition result)
    {
        foreach (var snapshot in snapshots)
        {
            if (snapshot.RoomPlayerId == roomPlayerId)
            {
                result = snapshot;
                return true;
            }
        }

        result = default;
        return false;
    }
}
#endif
