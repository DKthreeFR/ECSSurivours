#if FANTASY_UNITY

using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics.Systems;
using Unity.Transforms;

/// <summary>
/// 将远端敌人的两份服务端快照平滑应用到 Unity ECS Transform。
/// 服务端当前以 10Hz 广播，若每次直接写 Transform，画面就会每 0.1 秒跳一次；
/// 本系统在渲染帧之间用 Lerp/Slerp 补足中间画面。
/// </summary>
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(PhysicsSystemGroup))]
public partial struct NetworkEnemyPositionSyncSystem : ISystem
{
    /// <summary>
    /// 每个客户端 ECS 帧推进所有远端敌人的位置和旋转插值。
    /// 网络快照到达时由 NetworkEnemySpawnSystem 更新插值目标，本系统只负责表现过渡。
    /// </summary>
    public void OnUpdate(ref SystemState state)
    {
        var deltaTime = SystemAPI.Time.DeltaTime;
        foreach (var (transform, interpolation) in
                 SystemAPI.Query<RefRW<LocalTransform>, RefRW<NetworkEnemyInterpolationState>>()
                     .WithAll<NetworkEnemyTag>()
                     .WithNone<CharacterDead>())
        {
            ref var interpolationState = ref interpolation.ValueRW;
            if (!interpolationState.IsInitialized)
            {
                continue;
            }

            interpolationState.ElapsedSeconds += deltaTime;
            var factor = interpolationState.DurationSeconds <= 0f
                ? 1f
                : math.saturate(interpolationState.ElapsedSeconds / interpolationState.DurationSeconds);

            transform.ValueRW.Position = math.lerp(
                interpolationState.FromPosition,
                interpolationState.TargetPosition,
                factor);
            transform.ValueRW.Rotation = math.slerp(
                interpolationState.FromRotation,
                interpolationState.TargetRotation,
                factor);
        }
    }
}
#endif
