#if FANTASY_UNITY
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Transforms;

/// <summary>
/// 将服务端本地玩家快照与客户端预测位置进行协调。
/// 这个系统只处理 LocalPlayerTag，远端玩家仍由远端插值系统负责。
/// </summary>
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(PhysicsSystemGroup))]
[UpdateAfter(typeof(PlayerInputSystem))]
public partial struct NetworkLocalPlayerPredictionSystem : ISystem
{
    /// <summary>
    /// 只有 Bridge 已经创建预测数据实体后，系统才开始运行。
    /// </summary>
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<NetworkPlayerPositionState>();
        state.RequireForUpdate<NetworkLocalPlayerPredictionState>();
    }

    /// <summary>
    /// 在每份新服务端快照到达后，执行一次“回滚到权威位置，再重放未确认输入”。
    /// 同一份快照在多个 Unity 帧中存在时，不会重复重放，避免玩家被重复加速。
    /// </summary>
    public void OnUpdate(ref SystemState state)
    {
        if (!SystemAPI.TryGetSingletonEntity<NetworkPlayerPositionState>(out var positionEntity) ||
            !SystemAPI.TryGetSingletonEntity<NetworkLocalPlayerPredictionState>(out var predictionEntity))
        {
            return;
        }

        var positionState = state.EntityManager.GetComponentData<NetworkPlayerPositionState>(positionEntity);
        var predictionState = state.EntityManager.GetComponentData<NetworkLocalPlayerPredictionState>(predictionEntity);
        if (!positionState.IsValid || !predictionState.IsValid ||
            predictionState.ServerTick <= predictionState.LastAppliedServerTick ||
            !state.EntityManager.HasBuffer<NetworkPlayerPosition>(positionEntity) ||
            !state.EntityManager.HasBuffer<NetworkLocalInput>(predictionEntity))
        {
            return;
        }

        var positions = state.EntityManager.GetBuffer<NetworkPlayerPosition>(positionEntity);
        var pendingInputs = state.EntityManager.GetBuffer<NetworkLocalInput>(predictionEntity);
        if (SystemAPI.TryGetSingleton<PlayerSettlementInputState>(out var settlement) && settlement.IsLocked)
            pendingInputs.Clear();
        var applied = false;

        foreach (var (transform, velocity, networkPlayer) in
                 SystemAPI.Query<RefRW<LocalTransform>, RefRW<PhysicsVelocity>, RefRO<NetworkRoomPlayer>>()
                     .WithAll<LocalPlayerTag>())
        {
            var identity = networkPlayer.ValueRO;
            if (!identity.IsValid || identity.RoomId != positionState.RoomId ||
                !TryGetPositionSnapshot(positions, identity.RoomPlayerId, out var serverPosition))
            {
                continue;
            }
            //当前位置
            var currentPosition = transform.ValueRO.Position;
            //权威位置
            var authoritativePosition = serverPosition.Position;
            // 服务端当前只模拟水平面，保留本地实体的 Y，避免把表现层高度误当成服务端地面坐标。
            authoritativePosition.y = currentPosition.y;

            // 先在临时变量中重放尚未确认的输入。
            // 这个结果才是“客户端收到该快照后理论上应该处于的位置”。
            // 不能直接拿当前服务端原始位置和本地位置比较，否则网络延迟本身会被误判为预测错误。
            //重放后位置 初始先以权威位置为起点经过下方计算重放后的位置
            var reconciledPosition = authoritativePosition;
            var replayedInputCount = 0;
            var lastMoveDirection = float2.zero;
            //重放未确认输入
            foreach (var input in pendingInputs)
            {
                var direction = input.MoveDirection;
                if (math.lengthsq(direction) <= 0.0001f)
                {
                    lastMoveDirection = float2.zero;
                    replayedInputCount++;
                    continue;
                }

                // 服务端只会在输入长度超过 1 时缩放到单位圆边界，
                // 不会把 (0.5, 0) 这样的摇杆半速输入强行变成全速。
                // 重放必须复用同一规则，否则客户端会比服务端多移动。
                var directionLengthSquared = math.lengthsq(direction);
                if (directionLengthSquared > 1f)
                {
                    direction *= math.rsqrt(directionLengthSquared);
                }
                //权威位置加上重放位置
                reconciledPosition += new float3(
                    direction.x,
                    0f,
                    direction.y) *
                    math.max(0f, serverPosition.MoveSpeed) *
                    NetworkLocalPlayerPredictionConstants.TickDeltaTime;
                lastMoveDirection = direction;
                replayedInputCount++;
            }
            //计算重放后位置与当前位置位置（也就是预测的位置）的误差
            var reconciliationError = new float2(
                currentPosition.x - reconciledPosition.x,
                currentPosition.z - reconciledPosition.z);
            var reconciliationErrorDistance = math.length(reconciliationError);

            // 记录 Tick 即使误差很小，也能保证同一快照不会在下一帧重复处理。
            predictionState.LastAppliedServerTick = positionState.ServerTick;
            predictionState.LastConfirmedInputTick = serverPosition.LastProcessedInputTick;
            applied = true;

            //如果误差很小 不做修正
            if (reconciliationErrorDistance <= NetworkLocalPlayerPredictionConstants.CorrectionThreshold)
            {
                continue;
            }

            // 误差确实超过阈值时才纠正，并在几个渲染帧内平滑靠近目标。
            // 这样服务端仍然是权威来源，但不会因为每次快照只有几厘米差异而产生硬回拉。
            var correctionFactor = math.saturate(
                1f - math.exp(-NetworkLocalPlayerPredictionConstants.CorrectionSmoothingSharpness *
                              math.max(0f, SystemAPI.Time.DeltaTime)));
                              //根据误差修正当前位置 插值平滑纠正
            transform.ValueRW.Position = math.lerp(
                currentPosition,
                reconciledPosition,
                correctionFactor);

            // 物理系统下一帧会根据 CharacterMoveDirection 重新设置速度；
            // 这里先清零，避免校正后继续沿着旧的 PhysicsVelocity 多移动一次。
            velocity.ValueRW.Linear = float3.zero;

            if (math.lengthsq(lastMoveDirection) > 0.0001f)
            {
                var movementDirection = new float3(lastMoveDirection.x, 0f, lastMoveDirection.y);
                transform.ValueRW.Rotation = quaternion.LookRotationSafe(
                    movementDirection,
                    math.up());
            }

            if (SystemAPI.Time.ElapsedTime >= predictionState.NextDiagnosticTime)
            {
                predictionState.NextDiagnosticTime = SystemAPI.Time.ElapsedTime + 1d;
                UnityEngine.Debug.Log(
                    $"[FantasyNetPrediction] 本地位置已校正并重放: " +
                    $"ServerTick={positionState.ServerTick}, " +
                    $"Error={reconciliationErrorDistance:F3}, ReplayedInputs={replayedInputCount}, " +
                    $"Authoritative=({authoritativePosition.x:F2},{authoritativePosition.z:F2}), " +
                    $"Predicted=({transform.ValueRO.Position.x:F2},{transform.ValueRO.Position.z:F2})");
            }
        }

        if (applied)
        {
            state.EntityManager.SetComponentData(predictionEntity, predictionState);
        }
    }

    /// <summary>
    /// 在当前完整位置快照中查找本地玩家对应的服务端位置。
    /// </summary>
    private static bool TryGetPositionSnapshot(
        DynamicBuffer<NetworkPlayerPosition> positions,
        long roomPlayerId,
        out NetworkPlayerPosition position)
    {
        foreach (var candidate in positions)
        {
            if (candidate.RoomPlayerId == roomPlayerId)
            {
                position = candidate;
                return true;
            }
        }

        position = default;
        return false;
    }
}
#endif
