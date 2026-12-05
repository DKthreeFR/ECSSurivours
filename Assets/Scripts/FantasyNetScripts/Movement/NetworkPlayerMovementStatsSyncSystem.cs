#if FANTASY_UNITY
using Unity.Entities;
using Unity.Mathematics;

/// <summary>
/// 将位置快照中的服务端权威移速写入网络玩家实体。
/// 购买 RPC 负责让本地玩家立即感受到属性变化；此系统则以 30Hz 快照持续确认，
/// 防止重连、实体重建或后续属性变化后客户端继续使用过期移速。
/// </summary>
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(NetworkPlayerIdentityBindingSystem))]
[UpdateBefore(typeof(CharacterMoveSystem))]
public partial struct NetworkPlayerMovementStatsSyncSystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<NetworkPlayerPositionState>();
    }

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
        foreach (var (moveSpeed, identity) in
                 SystemAPI.Query<RefRW<CharacterMoveSpeed>, RefRO<NetworkRoomPlayer>>())
        {
            var player = identity.ValueRO;
            if (!player.IsValid || player.RoomId != snapshotState.RoomId ||
                !NetworkPlayerSnapshotUtility.TryFind(snapshots, player.RoomPlayerId, out var snapshot))
            {
                continue;
            }

            moveSpeed.ValueRW.Value = math.max(0f, snapshot.MoveSpeed);
        }
    }

}
#endif
