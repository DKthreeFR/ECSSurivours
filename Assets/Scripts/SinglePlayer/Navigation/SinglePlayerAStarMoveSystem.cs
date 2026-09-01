using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

/// <summary>
/// 让单机敌人沿 A* 路径移动。
///
/// 这个系统只负责写 CharacterMoveDirection，真正修改 LocalTransform 和 PhysicsVelocity
/// 仍由现有 CharacterMoveSystem 处理，因此不会复制角色移动、旋转和死亡逻辑。
/// 远程敌人的路径终点由路径系统放在停止距离处，Boss 和近战敌人直接追踪玩家。
/// </summary>
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(EnemyMoveToPlayerSystem))]
[UpdateAfter(typeof(YuanChengEnemyMoveSystem))]
[UpdateBefore(typeof(CharacterMoveSystem))]
public partial struct SinglePlayerAStarMoveSystem : ISystem
{
    // 到达 waypoint 中心的这个距离后，开始消费下一个路径节点。
    private const float WaypointReachDistance = 0.35f;
    // 方向插值强度；数值越大，转向越快。
    private const float DirectionSharpness = 12f;

    public void OnUpdate(ref SystemState state)
    {
        if (!SystemAPI.TryGetSingleton<SinglePlayerAStarGridState>(out var grid) ||
            !grid.IsReady || !grid.Data.IsCreated)
        {
            return;
        }

        var deltaTime = SystemAPI.Time.DeltaTime;

        // A* 只匹配单机敌人；死亡实体和网络实体由其他系统处理。
        foreach (var (transform, direction, agent, path) in
                     SystemAPI.Query<RefRO<LocalTransform>, RefRW<CharacterMoveDirection>,
                                 RefRW<SinglePlayerAStarAgent>, DynamicBuffer<SinglePlayerAStarPathNode>>()
                     .WithAll<EnemyTag, SinglePlayerAStarMeleeTag>()
                     .WithNone<CharacterDead>()
                     .WithNone<NetworkEnemyTag>())
        {
            if (!agent.ValueRO.HasPath || path.IsEmpty)
            {
                // 没有路线时平滑刹车，避免方向突然从旧值跳成零。
                direction.ValueRW.Value = math.lerp(
                    direction.ValueRO.Value,
                    float3.zero,
                    1f - math.exp(-DirectionSharpness * deltaTime));
                continue;
            }

            // 防御性限制索引，防止路径重算和移动消费交错时越界。取出当前怪物所在的路径节点。
            var pathIndex = math.clamp(agent.ValueRO.PathIndex, 0, path.Length - 1);
            //把网格坐标转换为世界坐标
            var waypoint = SinglePlayerAStarGridUtility.CellToWorld(grid, path[pathIndex].Cell);
            //计算敌人应该往哪里走 敌人当前位置 → waypoint
            var planarOffset = new float2(
                waypoint.x - transform.ValueRO.Position.x,
                waypoint.z - transform.ValueRO.Position.z);

            // 当前节点已经到达时，切换到下一个节点；最后一个节点到达后停止。
            //距离下一个节点小于等于这个范围时就算做时到达这个节点 于是敌人所在的路径节点更新为下一个节点
            if (math.lengthsq(planarOffset) <= WaypointReachDistance * WaypointReachDistance)
            { 
              //如果还没到达路径终点
                if (pathIndex + 1 < path.Length)
                {
                    pathIndex++;
                    agent.ValueRW.PathIndex = pathIndex;
                    //计算出下一个路径移动方向
                    waypoint = SinglePlayerAStarGridUtility.CellToWorld(grid, path[pathIndex].Cell);
                    planarOffset = new float2(
                        waypoint.x - transform.ValueRO.Position.x,
                        waypoint.z - transform.ValueRO.Position.z);
                }
                else
                {
                  //如果到达路径终点 则平滑刹车
                    direction.ValueRW.Value = math.lerp(
                        direction.ValueRO.Value,
                        float3.zero,
                        1f - math.exp(-DirectionSharpness * deltaTime));
                    continue;
                }
            }

            // CharacterMoveSystem 使用方向的 x/y 分量映射到世界 x/z 平面。
            var planarDirection = math.normalizesafe(planarOffset);
            var desiredDirection = new float3(planarDirection.x, planarDirection.y, 0f);
            //给敌人写入移动方向
            direction.ValueRW.Value = math.lerp(
                direction.ValueRO.Value,
                desiredDirection,
                1f - math.exp(-DirectionSharpness * deltaTime));
        }
    }
}
