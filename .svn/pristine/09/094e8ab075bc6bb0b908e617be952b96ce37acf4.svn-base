#if FANTASY_UNITY
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics.Systems;
using Unity.Transforms;

/// <summary>
/// 将服务端位置快照插值应用到远端玩家 ECS 实体。
/// 这个系统只同步带 RemotePlayerTag 的实体，绝不覆盖本地玩家的位置，
/// 因为本地玩家接下来需要保留自己的预测、确认与回滚流程。
/// </summary>
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(PhysicsSystemGroup))]
public partial struct NetworkRemotePlayerPositionSyncSystem : ISystem
{
    /// <summary>
    /// 声明系统依赖由 FantasyNetworkEcsBridge 创建的位置快照元数据实体。
    /// 网络尚未连接或尚未收到第一份快照时，系统不会进行任何位置写入。
    /// </summary>
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<NetworkPlayerPositionState>();
    }

    /// <summary>
    /// 每帧把服务端位置快照平滑显示到匹配的远端玩家实体。
    /// 新快照到达时，系统将“上一目标位置 -> 新目标位置”作为一段插值；
    /// 同一份快照在多个渲染帧中被读取时，只推进显示时间，不会反复重置插值起点。
    /// </summary>
    public void OnUpdate(ref SystemState state)
    {
        if (!SystemAPI.TryGetSingletonEntity<NetworkPlayerPositionState>(out var snapshotEntity))
        {
            return;
        }

        var snapshotState = state.EntityManager.GetComponentData<NetworkPlayerPositionState>(snapshotEntity);
        if (!snapshotState.IsValid ||
            !state.EntityManager.HasBuffer<NetworkPlayerPosition>(snapshotEntity))
        {
            return;
        }

        var snapshots = state.EntityManager.GetBuffer<NetworkPlayerPosition>(snapshotEntity);

        foreach (var (transform, networkPlayer, interpolation) in
                 SystemAPI.Query<RefRW<LocalTransform>, RefRO<NetworkRoomPlayer>,
                         RefRW<NetworkRemotePlayerInterpolationState>>()
                     .WithAll<RemotePlayerTag>())
        {
            var identity = networkPlayer.ValueRO;
            if (!identity.IsValid || identity.RoomId != snapshotState.RoomId)
            {
                continue;
            }

            if (!TryGetPositionSnapshot(snapshots, identity.RoomPlayerId, out var positionSnapshot))
            {
                continue;
            }

            // 服务端当前只权威模拟地面平面：PositionY=0 表示脚底所在的地面，
            // 但 Unity Player.prefab 的 Transform 原点在模型中心（离地 1.02）。
            // 因此显示远端模型前补回中心高度，避免模型下半部分被地面裁掉。
            // 后续接入服务器权威 Y 轴运动（跳跃、坡面、击退）时，应改为直接使用服务端 PositionY。
            var presentationPosition = positionSnapshot.Position;
            presentationPosition.y += NetworkPlayerPresentationConstants.PlayerCenterHeightAboveGround;

            ref var interpolationState = ref interpolation.ValueRW;
            if (!interpolationState.IsInitialized)
            {
                // 第一份快照没有前一份服务端位置可供插值，直接落到它的位置，
                // 避免远端刚出现时从临时出生点缓慢飘向真实位置。
                interpolationState.FromPosition = presentationPosition;
                interpolationState.TargetPosition = presentationPosition;
                interpolationState.FromRotation = transform.ValueRO.Rotation;
                interpolationState.TargetRotation = transform.ValueRO.Rotation;
                interpolationState.HasRotationTarget = true;
                interpolationState.TargetServerTick = snapshotState.ServerTick;
                interpolationState.ElapsedSeconds = 0f;
                interpolationState.DurationSeconds = NetworkRemotePlayerInterpolationConstants.ServerTickIntervalSeconds;
                interpolationState.IsInitialized = true;
                transform.ValueRW.Position = presentationPosition;
                continue;
            }

            if (snapshotState.ServerTick > interpolationState.TargetServerTick)
            {
                // 新快照到达：上一目标是连续轨迹的起点，新快照是新的终点。
                // 这样远端显示会稳定落后约一个快照间隔，以连续画面换取小的显示延迟。
                // 旋转也从相邻两份权威位置的 X/Z 位移推导，并使用同一段插值时间。
                // 远端没有本地键盘输入，读取本地输入会让每个客户端看到不同的朝向，
                // 因此这里必须只使用服务端快照数据。
                var movementDirection = presentationPosition - interpolationState.TargetPosition;
                movementDirection.y = 0f;
                if (math.lengthsq(movementDirection) > 0.0001f)
                {
                    interpolationState.FromRotation = interpolationState.HasRotationTarget
                        ? interpolationState.TargetRotation
                        : transform.ValueRO.Rotation;
                    interpolationState.TargetRotation = quaternion.LookRotationSafe(
                        math.normalizesafe(movementDirection),
                        math.up());
                    interpolationState.HasRotationTarget = true;
                }

                var tickGap = snapshotState.ServerTick - interpolationState.TargetServerTick;
                if (tickGap < 1)
                {
                    tickGap = 1;
                }
                interpolationState.FromPosition = interpolationState.TargetPosition;
                interpolationState.TargetPosition = presentationPosition;
                interpolationState.TargetServerTick = snapshotState.ServerTick;
                interpolationState.ElapsedSeconds = 0f;
                interpolationState.DurationSeconds = math.min(
                    (float)tickGap * NetworkRemotePlayerInterpolationConstants.ServerTickIntervalSeconds,
                    NetworkRemotePlayerInterpolationConstants.MaximumInterpolationDurationSeconds);
            }

            interpolationState.ElapsedSeconds += SystemAPI.Time.DeltaTime;
            var interpolationFactor = interpolationState.DurationSeconds <= 0f
                ? 1f
                : math.saturate(interpolationState.ElapsedSeconds / interpolationState.DurationSeconds);
            transform.ValueRW.Position = math.lerp(
                interpolationState.FromPosition,
                interpolationState.TargetPosition,
                interpolationFactor);

            // 与位置使用相同的插值因子。slerp 适合四元数旋转，
            // 比直接线性混合欧拉角更稳定，也不会在 0/360 度边界突然反向旋转。
            // 静止快照不会改写 TargetRotation，因此角色会自然保持最后一次移动朝向。
            if (interpolationState.HasRotationTarget)
            {
                transform.ValueRW.Rotation = math.slerp(
                    interpolationState.FromRotation,
                    interpolationState.TargetRotation,
                    interpolationFactor);
            }
        }
    }

    /// <summary>
    /// 在当前完整房间快照中查找指定远端成员的位置。
    /// V1 房间人数很少，线性查找比维护额外映射表更直观；人数扩大后可替换为按 ID 建立的查找表。
    /// </summary>
    /// <param name="snapshots">同一 ServerTick 的完整房间位置列表。</param>
    /// <param name="roomPlayerId">要查找的远端玩家房间成员 ID。</param>
    /// <param name="positionSnapshot">找到时返回该成员的权威位置。</param>
    /// <returns>当前快照中存在目标成员位置时返回 true。</returns>
    private static bool TryGetPositionSnapshot(
        DynamicBuffer<NetworkPlayerPosition> snapshots,
        long roomPlayerId,
        out NetworkPlayerPosition positionSnapshot)
    {
        foreach (var snapshot in snapshots)
        {
            if (snapshot.RoomPlayerId == roomPlayerId)
            {
                positionSnapshot = snapshot;
                return true;
            }
        }

        positionSnapshot = default;
        return false;
    }
}
#endif
