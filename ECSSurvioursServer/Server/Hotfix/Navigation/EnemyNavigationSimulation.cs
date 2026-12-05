namespace Fantasy;

/// <summary>保存敌人路径，并让服务端敌人沿 A* 路径移动。</summary>
public static class EnemyNavigationSimulation
{
    private const int ProjectionRadius = 8;
    // EnemyId       PathState
    // --------------------------------
    // 1001          Enemy 1001 的路径
    // 1002          Enemy 1002 的路径
    // 1003          Enemy 1003 的路径
    private static readonly Dictionary<long, PathState> Paths = new();

    /// <summary>使用 A* 更新房间内所有敌人。</summary>
    /// 它由 EnemySimulationRunner 每 0.1 秒调用一次：
    public static void Move(Room room, NavigationGrid grid)
    {
        //如果房间没有敌人，或者没有玩家，就不需要计算。
        if (room.Enemies.Count == 0 || room.Members.Count == 0)
        {
            return;
        }
        //计算每次移动距离 step表示在每个tick中敌人易懂的距离
        var step = EnemyConstants.MoveSpeed * EnemyConstants.TickIntervalSeconds;
        foreach (var enemy in room.Enemies.Values)
        {
            //找到最近存活玩家
            if (!EnemyTargeting.TryFindNearestLivingPlayer(room, enemy, out var target, out var distance))
            {
                continue;
            }

            // A* 开启时不能再穿过障碍；没有合法路径就原地等待下一次重算。
            //获取或重新计算路径
            if (!TryGetPath(enemy, target, grid, out var pathState))
            {
                continue;
            }

            if (enemy.TypeId == EnemyTypes.Ranged)
            {
                MoveRanged(enemy, target, distance, pathState, grid, step);
            }
            else
            {
                MoveTowardsNextNode(enemy, pathState, grid, step);
            }
        }
    }

    /// <summary>敌人死亡或移除时清理对应缓存。</summary>
    public static void Remove(long enemyId) => Paths.Remove(enemyId);

    /// <summary>返回敌人当前路径及起始下标，供快照同步使用，避免复制剩余列表。</summary>
    public static bool TryGetRemainingPath(long enemyId, out List<NavigationCell> nodes,
        out int startIndex)
    {
        if (Paths.TryGetValue(enemyId, out var state) && state.HasPath &&
            state.NextNode < state.Nodes.Count)
        {
            nodes = state.Nodes;
            startIndex = state.NextNode;
            return true;
        }

        nodes = null!;
        startIndex = 0;
        return false;
    }

    /// <summary>清理整个房间的路径缓存。</summary>
    public static void Clear(Room room)
    {
        foreach (var enemy in room.Enemies.Values)
        {
            Paths.Remove(enemy.Id);
        }
    }

    /// <summary>
    /// 将刷怪候选点投影到导航网格上的可走格中心。
    /// 服务端生成和服务端寻路使用同一套投影规则，避免敌人出生在障碍物内。
    /// </summary>
    public static bool TryProjectSpawnPosition(NavigationGrid grid,
        float x, float z, out float projectedX, out float projectedZ)
    {
        var sourcePosition = grid.WorldToCell(x, z);
        var source = new NavigationCell(sourcePosition.X, sourcePosition.Z);
        var nearest = FindNearestWalkable(grid, source);
        if (!nearest.HasValue)
        {
            projectedX = x;
            projectedZ = z;
            return false;
        }

        var world = grid.CellToWorld(nearest.Value.X, nearest.Value.Z);
        projectedX = world.X;
        projectedZ = world.Z;
        return true;
    }

    private static bool TryGetPath(Enemy enemy, RoomPlayer target, NavigationGrid grid,
        out PathState state)
    {
        //如果这是敌人第一次移动：就创建一份新的 PathState。
        if (!Paths.TryGetValue(enemy.Id, out state!))
        {
            state = new PathState();
            Paths.Add(enemy.Id, state);
        }
        //把敌人和玩家的世界坐标转换为网格坐标
        var startPosition = grid.WorldToCell(enemy.PositionX, enemy.PositionZ);
        var targetPosition = grid.WorldToCell(target.PositionX, target.PositionZ);
        //保证起点和终点可走
        var start = FindNearestWalkable(grid, new NavigationCell(startPosition.X, startPosition.Z));
        var targetCell = FindNearestWalkable(grid, new NavigationCell(targetPosition.X, targetPosition.Z));
        if (!start.HasValue || !targetCell.HasValue)
        {
            state.HasPath = false;
            return false;
        }

        state.RepathTimer -= EnemyConstants.TickIntervalSeconds;
        //判断目标是否发生变化以减少不必要的重算
        var targetChanged = state.TargetCell != targetCell.Value;
        //判断是否需要重新寻路
        var needsRepath = state.HasPath ? 
            targetChanged || state.RepathTimer <= 0f || state.Nodes.Count == 0
            : state.RepathTimer <= 0f;
        
        //没必要重算时使用旧的路径
        if (!needsRepath)
        {
            return true;
        }

        //重算路径 
        state.RepathTimer = EnemyConstants.AStarRepathInterval;
        state.TargetCell = targetCell.Value;
        state.NextNode = 1;
        List<NavigationCell> nodes;
        //调用A星寻路 返回出路径来
        state.HasPath = AStarPathfinder.TryFindPath(grid, start.Value, targetCell.Value, out nodes);
        state.Nodes = nodes;
        return state.HasPath;
    }

    private static void MoveTowardsNextNode(Enemy enemy, PathState state,
        NavigationGrid grid, float step)
    {
        // NextNode是索引
        while (state.NextNode < state.Nodes.Count)
        {
            var node = grid.CellToWorld(state.Nodes[state.NextNode].X, state.Nodes[state.NextNode].Z);
            var dx = node.X - enemy.PositionX;
            var dz = node.Z - enemy.PositionZ;
            var distance = MathF.Sqrt(dx * dx + dz * dz);
            if (distance > EnemyConstants.AStarWaypointArrivalDistance)
            {
                MoveTowards(enemy, dx, dz, distance, MathF.Min(step, distance));
                return;
            }

            state.NextNode++;
        }
    }

    private static void MoveRanged(Enemy enemy, RoomPlayer target, float distance,
        PathState state, NavigationGrid grid, float step)
    {
        if (distance > EnemyConstants.RangedStoppingDistance + step)
        {
            MoveTowardsNextNode(enemy, state, grid, step);
            return;
        }

        // 保留旧逻辑：远程敌人过近时后退，维持攻击距离。
        if (distance < EnemyConstants.RangedStoppingDistance - step)
        {
            var dx = enemy.PositionX - target.PositionX;
            var dz = enemy.PositionZ - target.PositionZ;
            var length = MathF.Sqrt(dx * dx + dz * dz);
            if (length > 0.0001f)
            {
                MoveTowards(enemy, dx, dz, length, step);
            }
        }
    }

    private static void MoveTowards(Enemy enemy, float dx, float dz,
        float distance, float amount)
    {
        enemy.RotationY = MathF.Atan2(dx, dz);
        enemy.PositionX += dx / distance * amount;
        enemy.PositionZ += dz / distance * amount;
    }

    private static NavigationCell? FindNearestWalkable(NavigationGrid grid, NavigationCell origin)
    {
        //先检查当前格子是否可走
        if (grid.IsWalkable(origin.X, origin.Z))
        {
            return origin;
        }       
        // 搜索周围格子
        for (var radius = 1; radius <= ProjectionRadius; radius++)
        {
            for (var x = origin.X - radius; x <= origin.X + radius; x++)
            {
                for (var z = origin.Z - radius; z <= origin.Z + radius; z++)
                {
                    if (Math.Max(Math.Abs(x - origin.X), Math.Abs(z - origin.Z)) != radius)
                    {
                        continue;
                    }

                    if (grid.IsWalkable(x, z))
                    {
                        return new NavigationCell(x, z);
                    }
                }
            }
        }

        return null;
    }

    private sealed class PathState
    {
        //完整路径
        public List<NavigationCell> Nodes { get; set; } = new();
        //目标格子
        public NavigationCell TargetCell { get; set; }
        //记录敌人当前正在前往路径中的哪个节点。
        public int NextNode { get; set; }
        //距离下一次允许重新计算路径还剩多少秒。
        public float RepathTimer { get; set; }
        //表示当前是否有有效路径。
        public bool HasPath { get; set; }
    }
}
