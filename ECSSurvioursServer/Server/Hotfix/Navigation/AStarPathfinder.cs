namespace Fantasy;

/// <summary>服务端 A* 使用的二维网格坐标。</summary>
/// 表示一个网格格子
public readonly record struct NavigationCell(int X, int Z);

/// <summary>
/// 在服务端导航网格上计算路径，不直接修改敌人或房间状态。
/// </summary>
public static class AStarPathfinder
{
    // 八方向移动：直走成本 10，斜走成本 14。
    //定义行走方向和成本
    private static readonly (int X, int Z, int Cost)[] Directions =
    {
        (1, 0, 10), (-1, 0, 10), (0, 1, 10), (0, -1, 10),
        (1, 1, 14), (1, -1, 14), (-1, 1, 14), (-1, -1, 14)
    };

    /// <summary>计算路径；返回的列表包含起点和目标点。</summary>
    public static bool TryFindPath(NavigationGrid grid, NavigationCell start,
        NavigationCell target, out List<NavigationCell> path)
    {
        //初始化返回出去的路径的List
        path = new List<NavigationCell>();
        //起点是障碍 或 终点是障碍物 就直接失败。
        if (!grid.IsWalkable(start.X, start.Z) || !grid.IsWalkable(target.X, target.Z))
        {
            return false;
        }

        // 只保存本次搜索实际访问到的格子，避免每只敌人都分配整张地图大小的数组。
        var costs = new Dictionary<int, int>(); //记录已经走到某格子的成本 从起点走到这个格子，目前最小需要多少成本 也就是g
        var cameFrom = new Dictionary<int, int>(); //当前格子是从哪个格子走过来的
        var closed = new HashSet<int>(); //记录已经处理完成的格子

        var startIndex = ToIndex(grid, start);
        var targetIndex = ToIndex(grid, target);
        //起点位置Cost为0
        costs[startIndex] = 0;

        // 旧节点允许重复入队，出队时用 closed 忽略已经处理过的项目。
        //下一步应该检查哪些格子 open表示待处理列表
        //使用优先队列 取出消耗最小的
        var open = new PriorityQueue<int, int>();
        //格子 它的优先级是计算从这个格子到目标格子的消耗 Heuristic 估算离目标还有多远
        open.Enqueue(startIndex, Heuristic(start, target));
        var searched = 0;
        
        //开始循环搜索 只要 open 里还有待处理的格子，就继续搜索
        while (open.TryDequeue(out var currentIndex, out _))
        {
            //如果这个已被处理过那就跳过
            if (!closed.Add(currentIndex))
            {
                continue;
            }
            
            //限制最大搜索节点数量
            if (++searched > EnemyConstants.AStarMaxSearchNodes)
            {
                return false;
            }
            // 如果当前节点就是目标 当 A* 取出来的当前节点就是目标节点，说明已经找到路线。
            if (currentIndex == targetIndex)
            {
                BuildPath(grid, cameFrom, startIndex, targetIndex, path);
                return path.Count > 0;
            }
            
            //如果还没到终点 见擦汗当前节点的八个方向
            var current = FromIndex(grid, currentIndex);
            foreach (var direction in Directions)
            {
                var next = new NavigationCell(current.X + direction.X, current.Z + direction.Z);
                //如果目标格子是障碍：直接跳过。 禁止从障碍角落斜穿
                if (!grid.IsWalkable(next.X, next.Z) ||
                    !CanCrossDiagonal(grid, current, direction.X, direction.Z))
                {
                    continue;
                }

                var nextIndex = ToIndex(grid, next);
                if (closed.Contains(nextIndex))
                {
                    continue;
                }
                
                //计算走到邻居的成本
                var newCost = costs[currentIndex] + direction.Cost;
                //只保留更短的路线
                if (costs.TryGetValue(nextIndex, out var oldCost) && newCost >= oldCost)
                {
                    continue;
                }
                //记录更好的路线
                //从起点走到 next 的成本是 newCost 其实应该说记录从上一个最优节点到新节点的Cost（应该）
                costs[nextIndex] = newCost;
                //记录父节点
                cameFrom[nextIndex] = currentIndex;
                //加入待处理列表 下一次从这里开始四面八方检索
                open.Enqueue(nextIndex, newCost + Heuristic(next, target));
            }
        }

        return false;
    }

    private static bool CanCrossDiagonal(NavigationGrid grid, NavigationCell current,
        int directionX, int directionZ)
    {
        // 禁止从两个障碍物的夹角斜穿过去。
        if (directionX == 0 || directionZ == 0)
        {
            return true;
        }

        return grid.IsWalkable(current.X + directionX, current.Z) &&
               grid.IsWalkable(current.X, current.Z + directionZ);
    }

    private static int Heuristic(NavigationCell from, NavigationCell to)
    {
        var dx = Math.Abs(from.X - to.X);
        var dz = Math.Abs(from.Z - to.Z);
        var diagonal = Math.Min(dx, dz);
        return diagonal * 14 + (Math.Max(dx, dz) - diagonal) * 10;
    }

    private static void BuildPath(NavigationGrid grid, Dictionary<int, int> cameFrom, int startIndex,
        int targetIndex, List<NavigationCell> path)
    {
        //创建反向路径 从终点往起点找路径
        var reversed = new List<NavigationCell>();
        var index = targetIndex;
        while (index >= 0)
        {
            reversed.Add(FromIndex(grid, index));
            if (index == startIndex)
            {
                break;
            }

            if (!cameFrom.TryGetValue(index, out index))
            {
                break;
            }
        }

        if (reversed.Count == 0 || ToIndex(grid, reversed[^1]) != startIndex)
        {
            return;
        }
        //反向路径 变为起点到终点
        reversed.Reverse();
        //将路径加入Path这个List将路径返回给外部
        path.AddRange(reversed);
    }

    private static int ToIndex(NavigationGrid grid, NavigationCell cell) => cell.Z * grid.Width + cell.X;

    private static NavigationCell FromIndex(NavigationGrid grid, int index) =>
        new(index % grid.Width, index / grid.Width);
}
