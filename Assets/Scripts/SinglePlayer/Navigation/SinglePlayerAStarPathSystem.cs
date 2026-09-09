// BurstCompile 让路径搜索 Job 可以被 Burst 编译为高性能原生代码。
using Unity.Burst;
// NativeArray 和 DynamicBuffer 相关原生数据类型。
using Unity.Collections;
// 允许并行 Job 按 slot 写入不同的数组分区。
using Unity.Collections.LowLevel.Unsafe;
// ECS 系统、实体、组件查找器。
using Unity.Entities;
// IJobParallelFor 和 JobHandle。
using Unity.Jobs;
// int2、float3、math 等数学类型和函数。
using Unity.Mathematics;
// LocalTransform：读取玩家和敌人的世界位置。
using Unity.Transforms;
// Debug.Log：只输出首条成功路径日志。
using UnityEngine;

/// <summary>
/// 单机敌人的 A* 路径计算系统。
///
/// 主线程只负责收集需要重算的敌人，真正的搜索放到并行 Job 中执行。
/// 每帧限制请求数量，避免大量敌人在同一帧重算造成卡顿尖峰。
/// 远程敌人的目标点是玩家周围的停止距离位置，Boss 和近战敌人的目标点是玩家位置。
/// </summary>
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateBefore(typeof(SinglePlayerAStarMoveSystem))]
public partial struct SinglePlayerAStarPathSystem : ISystem
{
    // 每只敌人自己的最短重算间隔；玩家移动到新格子时也会触发下一次请求。
    private const float RepathInterval = 1f;
    // 防止起点和目标不可达时搜索无限循环。
    private const int MaxSearchIterations = 20000;
    // 把一帧内的搜索工作分批提交，避免敌人同时生成造成主线程尖峰。
    private const int MaxRequestsPerFrame = 80;

    private NativeArray<int> costs;
    private NativeArray<int> cameFrom;
    private NativeArray<int> open;
    private NativeArray<byte> closed;
    private NativeArray<PathJobResult> results;
    private int cellCount;
    private int openStride;
    private int pendingResultCount;
    private bool loggedPath;

    public void OnCreate(ref SystemState state)
    {
        // 没有地图或玩家时系统不会执行 OnUpdate 的主体逻辑。
        state.RequireForUpdate<SinglePlayerAStarGridState>();
        state.RequireForUpdate<PlayerTag>();
        pendingResultCount = 0;
        // 只记录一次路径成功日志，避免大量敌人刷屏。
        loggedPath = false;
    }

    public void OnUpdate(ref SystemState state)
    {
        // 网格由 GridSystem 发布；未完成时本系统安静等待。
        if (!SystemAPI.TryGetSingleton<SinglePlayerAStarGridState>(out var grid) ||
            !grid.IsReady || !grid.Data.IsCreated)
        {
            return;
        }

        // 单机只有一个本地玩家，所有敌人暂时共享这个追踪目标。 查找玩家
        var playerEntity = SystemAPI.GetSingletonEntity<PlayerTag>();
        // 玩家实体必须有 Transform，否则当前帧无法得到目标位置。
        if (!state.EntityManager.HasComponent<LocalTransform>(playerEntity))
        {
            return;
        }

        // 上一帧的 Job 必须完成后，主线程才能安全地读取结果并遍历路径 Buffer。
        // 先收割上一批 Job，才能读取它写入的 Agent 和路径 Buffer。
        //等待上一批 Job 完成，确保它写入的 Agent 和路径 Buffer 可以安全读取。
        state.Dependency.Complete();
        LogFirstCompletedPath();
        //准备 A* 需要的成本数组、Open 数组、Closed 数组等工作内存。
        // 这些数组只在地图大小改变时重新创建，平时会复用。
        EnsureWorkspace(grid.Width * grid.Height);

        //将玩家位置变为在网格中的格子位置
        var playerCell = SinglePlayerAStarGridUtility.WorldToCell(
            grid, SystemAPI.GetComponent<LocalTransform>(playerEntity).Position);
        // 保存玩家的世界位置，远程敌人需要用它计算停止距离目标点。
        var playerPosition = SystemAPI.GetComponent<LocalTransform>(playerEntity).Position;
        // 只读查找远程配置，避免在收集阶段修改敌人组件。
        var rangedLookup = SystemAPI.GetComponentLookup<RangedEnemyData>(true);
        // 本帧时间步长，用于递减每只敌人的重算计时器。
        var deltaTime = SystemAPI.Time.DeltaTime;
        // 固定容量的请求列表，容量就是本帧的搜索预算。//创建本帧的请求数组当前定义一帧最多做八个敌人的寻路请求
        var requests = new NativeArray<PathRequest>(MaxRequestsPerFrame, Allocator.TempJob,
            NativeArrayOptions.UninitializedMemory);
        // 实际收集到的请求数量可能小于容量。
        var requestCount = 0;

        // 这里只收集请求，不在主线程执行 A* 的搜索循环。
        foreach (var (transform, agent, path, enemyEntity) in
                 SystemAPI.Query<RefRO<LocalTransform>, RefRW<SinglePlayerAStarAgent>,
                                 DynamicBuffer<SinglePlayerAStarPathNode>>()
                     .WithAll<EnemyTag, SinglePlayerAStarMeleeTag>()
                     .WithNone<CharacterDead, NetworkEnemyTag>()
                     .WithEntityAccess())
        {
          //每个敌人只减少自己的重算计时器
            agent.ValueRW.RepathTimer -= deltaTime;
            // 根据敌人类型计算本次路径应该到达的网格格子。
            var targetCell = GetTargetCell(grid, playerPosition, playerCell,
                transform.ValueRO.Position, enemyEntity, rangedLookup);
                //判断玩家所在的格子是否发生变化了
            var targetChanged = !agent.ValueRO.TargetCell.Equals(targetCell);
            // 无路径的敌人也遵守重试间隔，避免某几个不可达敌人占满本帧预算。
            //如果还没到重算时间那就不计算
            if (agent.ValueRO.RepathTimer > 0f ||
                (!targetChanged && agent.ValueRO.HasPath))
            {
                continue;
            }

            // 超出本帧预算的敌人保留 RepathTimer <= 0，下一帧会优先处理它们。
            if (requestCount >= MaxRequestsPerFrame)
            {
                continue;
            }

            //处理重算路径 将重算时间重新调整为重算间隔时间
            agent.ValueRW.RepathTimer = RepathInterval;
            // 把 ECS 数据转换成 Job 可直接读取的纯值请求。
            requests[requestCount++] = new PathRequest
            {
              //这个请求是一个自定义的结构体包括
                Enemy = enemyEntity,//请求时敌人本身实体
                Position = transform.ValueRO.Position,//请求时敌人当前位置
                TargetCell = targetCell,//请求时敌人目标格子
            };
        }

        //记录待处理的寻路请求数量
        pendingResultCount = requestCount;
        // 没有请求时释放临时数组并结束本帧。
        if (requestCount == 0)
        {
            requests.Dispose();
            return;
        }

        // 把临时请求数组和持久工作区交给并行 Job。
        var pathJob = new PathSearchJob
        {
            Grid = grid,//包含网格地图咋里面
            Requests = requests,
            Costs = costs,//每个格子的移动成本
            CameFrom = cameFrom,//每个格子的父节点
            Open = open,// 待处理格子
            Closed = closed,//已处理格子
            Results = results,//当前到寻路目的地的花费
            AgentLookup = SystemAPI.GetComponentLookup<SinglePlayerAStarAgent>(),
            PathLookup = SystemAPI.GetBufferLookup<SinglePlayerAStarPathNode>(),
        };

        var handle = pathJob.Schedule(requestCount, 1, state.Dependency);
        // 将数组释放绑定到 Job 完成之后，防止 Job 仍在读取时数组被释放。
        // Job 完成后再释放请求数组；系统依赖也要包含这次释放操作。
        state.Dependency = requests.Dispose(handle);
    }

    public void OnDestroy(ref SystemState state)
    {
        state.Dependency.Complete();
        DisposeWorkspace();
    }

    private void EnsureWorkspace(int requiredCellCount)
    {
        // 网格尺寸没变就继续复用已有内存，不在每帧分配数组。
        //判断网格数和网格尺寸是否匹配
        //情况一：网格无效requiredCellCount <= 0
        //情况二：之前已经创建过相同大小的工作区costs.IsCreated && cellCount == requiredCellCount 那么就继续复用原来的数组。 这样不会每帧执行：创建数组 销毁数组
        if (requiredCellCount <= 0 ||
            (costs.IsCreated && cellCount == requiredCellCount))
        {
            return;
        }

        // 地图大小变了时，旧数组尺寸不再匹配，需要整体重建。释放旧的内存
        DisposeWorkspace();
        // 记录本次网格的格子总数，后面计算每个 slot 的起始偏移。
        cellCount = requiredCellCount;
        // Open 采用固定槽位，保证 Job 内无需分配托管集合。
        openStride = math.max(cellCount, MaxSearchIterations * 8);
        // 一个 slot 对应一个并行搜索请求。 //一帧最多同时计算 8 只敌人的路径
        var slotCount = MaxRequestsPerFrame;
        //因此需要准备 8 份独立的搜索空间：每个 slot 都有自己的一套： 成本数组 父节点数组 Open 数组 Closed 数组
        // Costs/CameFrom/Closed 使用 cellCount * slotCount 的分段空间。
        costs = new NativeArray<int>(cellCount * slotCount, Allocator.Persistent,
            NativeArrayOptions.UninitializedMemory);
        cameFrom = new NativeArray<int>(cellCount * slotCount, Allocator.Persistent,
            NativeArrayOptions.UninitializedMemory);
        closed = new NativeArray<byte>(cellCount * slotCount, Allocator.Persistent,
            NativeArrayOptions.UninitializedMemory);
        open = new NativeArray<int>(openStride * slotCount, Allocator.Persistent,
            NativeArrayOptions.UninitializedMemory);
        results = new NativeArray<PathJobResult>(slotCount, Allocator.Persistent,
            NativeArrayOptions.ClearMemory);
    }

    private void DisposeWorkspace()
    {
        // NativeArray 不受 GC 管理，必须逐个判断并释放。
        if (costs.IsCreated) costs.Dispose();
        if (cameFrom.IsCreated) cameFrom.Dispose();
        if (open.IsCreated) open.Dispose();
        if (closed.IsCreated) closed.Dispose();
        if (results.IsCreated) results.Dispose();
        cellCount = 0;
        openStride = 0;
    }

    private void LogFirstCompletedPath()
    {
        // 只在有上一批结果且尚未打印过时扫描结果。
        if (loggedPath || !results.IsCreated)
        {
            return;
        }

        for (var index = 0; index < pendingResultCount; index++)
        {
            // 失败结果没有可展示的路径，继续检查下一个请求。
            var result = results[index];
            if (result.Success == 0)
            {
                continue;
            }

            loggedPath = true;
            Debug.Log($"[SinglePlayerAStar] 路径已计算: Enemy={result.Enemy}, " +
                      $"Start=({result.Start.x},{result.Start.y}), " +
                      $"Target=({result.Target.x},{result.Target.y}), Nodes={result.Nodes}");
            break;
        }
    }

    private static int2 GetTargetCell(in SinglePlayerAStarGridState grid,
        float3 playerPosition, int2 playerCell, float3 enemyPosition, Entity enemy,
        in ComponentLookup<RangedEnemyData> rangedLookup)
    {
        // 没有远程数据的敌人（近战和 Boss）直接追踪玩家格子。
        if (!rangedLookup.HasComponent(enemy))
        {
            return playerCell;
        }

        // 远程敌人沿 A* 走到玩家周围的停止距离，而不是走到玩家身体内部。
        var toPlayer = playerPosition - enemyPosition;
        var planar = new float2(toPlayer.x, toPlayer.z);
        var distance = math.length(planar);
        if (distance <= 0.001f)
        {
            return playerCell;
        }

        var stopDistance = math.max(0f, rangedLookup[enemy].StoppingDistance);
        // 远程敌人的目标点沿敌人与玩家连线反方向后退 StoppingDistance。
        var desired = playerPosition -
                      new float3(planar.x / distance, 0f, planar.y / distance) * stopDistance;
        return SinglePlayerAStarGridUtility.WorldToCell(grid, desired);
    }

    private struct PathRequest
    {
        // 要更新路径的敌人实体。
        public Entity Enemy;
        // 请求创建时敌人的世界位置，用来求起点格。
        public float3 Position;
        // 目标世界位置转换后的网格格子。
        public int2 TargetCell;
    }

    private struct PathJobResult
    {
        // 结果属于哪一个敌人，日志使用。
        public Entity Enemy;
        // 实际找到的起点和目标格，日志使用。
        public int2 Start;
        public int2 Target;
        public int Nodes;
        public byte Success;
    }

    [BurstCompile]
    private struct PathSearchJob : IJobParallelFor
    {
        // 所有线程共享同一份只读地图。
        [ReadOnly] public SinglePlayerAStarGridState Grid;
        // 主线程收集好的纯值请求列表。
        [ReadOnly] public NativeArray<PathRequest> Requests;

        // 每个并行槽位使用一段独立内存，因此不会发生搜索数据互相覆盖。
        [NativeDisableParallelForRestriction] public NativeArray<int> Costs;
        [NativeDisableParallelForRestriction] public NativeArray<int> CameFrom;
        [NativeDisableParallelForRestriction] public NativeArray<int> Open;
        [NativeDisableParallelForRestriction] public NativeArray<byte> Closed;
        [NativeDisableParallelForRestriction] public NativeArray<PathJobResult> Results;

        // 每个 Job 只写自己请求对应的实体，关闭并行索引限制以支持 BufferLookup。
        [NativeDisableParallelForRestriction] public ComponentLookup<SinglePlayerAStarAgent> AgentLookup;
        [NativeDisableParallelForRestriction] public BufferLookup<SinglePlayerAStarPathNode> PathLookup;

        public void Execute(int slot)
        {
            // slot 是本请求在共享工作区中的分区编号。
            var request = Requests[slot];
            // 先创建默认失败结果；任何一步失败都会保留 Success=0。
            var result = new PathJobResult
            {
                Enemy = request.Enemy,
                Target = request.TargetCell,
            };
            // Job 可以直接访问该实体的 Buffer 和 Agent 组件。
            var path = PathLookup[request.Enemy];
            var agent = AgentLookup[request.Enemy];
            // 当前 slot 在成本数组中的起点，防止并行请求互相覆盖。
            //计算当前 slot 的内存区间
            //如果地图有 10000 个格子：slot 0 使用 costs[0..9999]
// slot 1 使用 costs[10000..19999]
// slot 2 使用 costs[20000..29999]
//假设地图有：
// 100 × 100 = 10000 个格子
//么每个敌人需要 10000 个成本位置：
// costs： 也就是在第0个敌人视角他有他自己的地图10000个格子 在第一个敌人视角它也拥有他自己视角的1万个格子
// ├── slot 0：0       到 9999
// ├── slot 1：10000   到 19999
// ├── slot 2：20000   到 29999
// └── slot 3：30000   到 39999
            var costBase = slot * (Grid.Width * Grid.Height);
            // Open 数组每个 slot 使用 openStride 个元素。
            var openBase = slot * (math.max(Grid.Width * Grid.Height, MaxSearchIterations * 8));
            // 目标可能需要被替换为附近可走格，因此先复制一份。
            var targetCell = request.TargetCell;

            // 敌人或目标可能落在障碍边缘，先寻找附近可走格再开始搜索。
            //修正起点和目标点
            //敌人可能站在障碍边缘，远程敌人的停止点也可能刚好落在障碍格。 因此系统会在附近最多 3 格范围内寻找可走格。
            if (!SinglePlayerAStarGridUtility.TryFindNearestWalkable(
                    Grid, SinglePlayerAStarGridUtility.WorldToCell(Grid, request.Position), 3,
                    out var startCell) ||
                !SinglePlayerAStarGridUtility.TryFindNearestWalkable(Grid, request.TargetCell, 3,
                    out targetCell) ||
                !TryBuildPath(Grid, costBase, openBase, startCell, targetCell, path))//TryBuildPath 这个方法才是真正执行 A* 搜索的地方。
            {
              //如果起点或目标都找不到可走格：
                path.Clear();
                agent.PathIndex = 0;
                // 保存请求目标，而不是最近可行走的回退格，避免目标落在障碍边缘时反复重算。
                agent.TargetCell = request.TargetCell;
                agent.HasPath = false;
                AgentLookup[request.Enemy] = agent;
                Results[slot] = result;
                return;
            }

            // 新路径从第 0 个节点开始消费。
            agent.PathIndex = 0;
            agent.TargetCell = request.TargetCell;
            agent.HasPath = path.Length > 0;
            AgentLookup[request.Enemy] = agent;

            result.Start = startCell;
            result.Target = targetCell;
            result.Nodes = path.Length;
            result.Success = (byte)(path.Length > 0 ? 1 : 0);
            Results[slot] = result;
            //路径构建完成提交回给Job 于是
            //Agent 已更新
// Path Buffer 已更新
// Results 已更新
//然后就有SinglePlayerAStarMoveSystem.cs来处理移动了
        }

        private bool TryBuildPath(in SinglePlayerAStarGridState grid,int costBase, int openBase, int2 start, int2 target,
            DynamicBuffer<SinglePlayerAStarPathNode> path)
        {
            // 路径重算时直接复用原 Buffer，不创建新的 Native 容器。
            path.Clear();
            //如果起点和目标相同
            if (start.Equals(target))
            {
                path.Add(new SinglePlayerAStarPathNode { Cell = target });
                return true;
                //如果起点和目标相同
            }

            var count = grid.Width * grid.Height;
            // 初始化本 slot 的搜索状态；其他并行 slot 使用自己的区间
            // //初始化搜索数组。
            for (var index = 0; index < count; index++)
            {
                Costs[costBase + index] = int.MaxValue; //所有格子暂时不可达
                CameFrom[costBase + index] = -1; //所有格子没有父节点
                Closed[costBase + index] = 0; // 所有格子尚未处理
            }

            //A* 内部需要使用一维下标。
            //假设：grid.Width = 100
            //start = (5, 3)
            //startIndex = 3 * 100 + 5 = 305; 因为前面做过将二维坐标压到1维数组中 targetIndex同理
            var startIndex = ToIndex(grid, start);
            var targetIndex = ToIndex(grid, target);
            // Open 从起点开始，起点累计成本 g=0。
            var openCount = 1;
            //吧起点放入Open数组
            Open[openBase] = startIndex;
            //起点累计成本 g=0
            //敌人处在他自己的第StartIndex位置是它的起点，将这个位置的Costs记录为0
            Costs[costBase + startIndex] = 0;
            //Open 中现在有 1 个待检查格子 这个格子是起点 起点的 g 成本是 0
            // Open：
            // [起点]

            // Closed：
            // 空

            // Costs：
            // 起点 = 0
            // 其他格 = 无限大
            var found = false;
            var iterations = 0;
            // 每次取出 f=g+h 最小的候选格，逐步扩展到目标。
            //只要 Open 里还有待检查格子 且 搜索次数没有超过 20000 就一直进行循环搜索
            //如果 Open 为空，说明没有路。 如果超过最大搜索次数，也认为失败，防止程序无限搜索。
            while (openCount > 0 && iterations++ < MaxSearchIterations)
            {
                // 找出当前估价 f 最小的候选在 Open 中的位置。
                //找出Open中 每次先找出最有希望的格子 cost最低的 计算f = g+h
                //例如： Open = [120, 45, 98] 如果 45 的 f 值最小：currentOpenIndex = 1
                var currentOpenIndex = FindLowestCost(grid, costBase, openBase, openCount, target);
                //取出Open数组中 最有希望的格子 cost最低的 计算f = g+h
                //var currentIndex = Open[openBase + currentOpenIndex];
                //currentIndex = 45
                var currentIndex = Open[openBase + currentOpenIndex];
                // 用 Open 尾部元素填补被取出的位置，避免移动整段数组。

                //所以currentOpenIndex = Open 数组中的位置 currentIndex     = 地图格子下标

                // //用最后一个元素覆盖被取走的位置
                //原始 Open：[120, 45, 98, 70] 取出位置 1 的 45： Open[1] = Open[3]
                openCount--;
                Open[openBase + currentOpenIndex] = Open[openBase + openCount];
               
                //如果当前格子已经处理过，就跳过。
                //为什么 Open 里可能出现重复格子？
// 因为代码发现更短路线时，会再次把同一个格子加入 Open，而不是修改原来的位置
                //第一次通过 A 到达 X，成本 50
                // 后来通过 B 到达 X，成本 30
                if (Closed[costBase + currentIndex] != 0)
                {
                    continue;
                }

                // 关闭当前格，后面不会再次展开它。也就是将当前消耗最低的格子在关闭列表中标记为1 也就是理解为将最低的格子加入关闭列表
                Closed[costBase + currentIndex] = 1;
                //判断是否到达目标格子
                if (currentIndex == targetIndex)
                {
                    found = true;
                    break;
                }
                //检查周围 8 个方向
                var currentCell = ToCell(grid, currentIndex);
                // 当前实现允许上下左右和四个对角方向。
                //把一维下标还原成二维坐标。
                for (var directionIndex = 0; directionIndex < 8; directionIndex++)
                {
                    var nextCell = currentCell + DirectionAt(directionIndex);
                    //检查遍历检查的格子可不可以走（周边这个格子可不可以走）
                    if (!CanStep(grid, currentCell, nextCell))
                    {
                        continue;
                    }

                    // 邻居通过检查后才转换为一维下标。
                    var nextIndex = ToIndex(grid, nextCell);
                    //如果下一个格子已经处理过，就跳过。
                    if (Closed[costBase + nextIndex] != 0)
                    {
                        continue;
                    }

                    // 直走成本 10，斜走成本约为 10 * 根号2，取 14。
                    var stepCost = nextCell.x == currentCell.x || nextCell.y == currentCell.y ? 10 : 14;
                    //当前格的 g 成本 + 走到邻居的成本
                    var nextCost = Costs[costBase + currentIndex] + stepCost;
                    //如果新的路线不比旧路线短，就放弃。
                    if (nextCost >= Costs[costBase + nextIndex])
                    {
                        continue;
                    }

                    // 找到更短的到达方式，更新 g 值和父节点。
                    Costs[costBase + nextIndex] = nextCost;//下一个位置的g值
                    CameFrom[costBase + nextIndex] = currentIndex;//下一个位置的父节点
                    //然后把邻居加入 Open： 这个邻居以后还需要被检查
                    if (openCount < math.max(grid.Width * grid.Height, MaxSearchIterations * 8))
                    {
                        Open[openBase + openCount++] = nextIndex;
                    }
                }
            }
            //如果搜索失败返回falseOpen 有这几种可能 已经为空，没有路 搜索次数超过 20000 起点和目标被障碍隔开
            if (!found)
            {
                return false;
            }

            // CameFrom 是“父节点”表；从终点反向追溯，再原地翻转得到正向路径。
            //通过 CameFrom 回溯路径 从目标节点开始反查
            var nodeCount = 0;
            var indexToAdd = targetIndex;
            var reachedStart = false;
            while (indexToAdd >= 0 && nodeCount < count)
            {
                path.Add(new SinglePlayerAStarPathNode { Cell = ToCell(grid, indexToAdd) });
                nodeCount++;
                //如果到达起点，就跳出循环
                if (indexToAdd == startIndex)
                {
                    reachedStart = true;
                    break;
                }

                indexToAdd = CameFrom[costBase + indexToAdd];
            }
            //如果到达起点失败，就清空路径
            if (!reachedStart)
            {
                path.Clear();
                return false;
            }
            //翻转路径 将数组中从终点反查到起点的路径翻转过来
            for (var index = 0; index < nodeCount / 2; index++)
            {
                var otherIndex = nodeCount - index - 1;
                var temporary = path[index];
                path[index] = path[otherIndex];
                path[otherIndex] = temporary;
            }

            //简化路径
            //例如 A* 原始结果：
// (1,1)
// (2,1)
// (3,1)
// (4,1)
// (5,2)
// (6,3)
//前四个点一直向右，没必要每一格都作为 waypoint。
// SimplifyPath 会变成：
// (1,1)
// (4,1)
// (5,2)
// (6,3)
            SimplifyPath(path);
            return true;
            #region 构建路径伪代码
            // 整个 TryBuildPath 可以简化成这段伪代
//             清空旧路径

// 如果起点等于目标：
//     保存目标
//     返回成功

// 初始化 Costs、CameFrom、Closed
// 把起点放入 Open

// 当 Open 不为空：
//     取 f 值最小的格子
//     从 Open 移除它
//     如果已经处理过，跳过
//     标记为 Closed

//     如果它是目标：
//         搜索成功
//         结束循环

//     检查周围 8 个邻居
//     跳过障碍和穿墙角移动
//     如果找到更短路线：
//         更新成本
//         记录父节点
//         加入 Open

// 如果没有找到目标：
//     返回失败

// 从目标沿 CameFrom 回到起点
// 翻转路径
// 删除同方向的冗余节点

// 返回成功
#endregion
        }

        private int FindLowestCost(in SinglePlayerAStarGridState grid,
            int costBase, int openBase, int openCount, int2 target)
        {
            var bestOpenIndex = 0;
            // int.MaxValue 表示目前还没有候选。
            var bestScore = int.MaxValue;
            // Open 当前是无序数组，因此这里线性扫描 f 值最小项。
            for (var index = 0; index < openCount; index++)
            {
                var cellIndex = Open[openBase + index];
                // f = 已走成本 g + 到目标的启发式估计 h。
                var score = Costs[costBase + cellIndex] + Heuristic(ToCell(grid, cellIndex), target);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestOpenIndex = index;
                }
            }

            return bestOpenIndex;
        }

        private static bool CanStep(in SinglePlayerAStarGridState grid, int2 from, int2 to)
        {
            // 目的格必须可走；对角移动还要禁止从两个障碍的夹角穿过去。
            if (!SinglePlayerAStarGridUtility.IsWalkable(grid, to))
            {
                return false;
            }

            var delta = to - from;
            if (math.abs(delta.x) == 1 && math.abs(delta.y) == 1)
            {
                return SinglePlayerAStarGridUtility.IsWalkable(grid, from + new int2(delta.x, 0)) &&
                       SinglePlayerAStarGridUtility.IsWalkable(grid, from + new int2(0, delta.y));
            }

            return true;
        }

        private static int2 DirectionAt(int index)
        {
            // 固定顺序返回 4 个正交方向和 4 个对角方向。
            switch (index)
            {
                case 0: return new int2(1, 0);
                case 1: return new int2(-1, 0);
                case 2: return new int2(0, 1);
                case 3: return new int2(0, -1);
                case 4: return new int2(1, 1);
                case 5: return new int2(1, -1);
                case 6: return new int2(-1, 1);
                default: return new int2(-1, -1);
            }
        }

        private static int Heuristic(int2 a, int2 b)
        {
            // 八方向移动使用对角距离启发式，与上面的 10/14 成本保持一致。
            var delta = math.abs(a - b);
            var diagonal = math.min(delta.x, delta.y);
            return diagonal * 14 + (math.max(delta.x, delta.y) - diagonal) * 10;
        }

        private static void SimplifyPath(DynamicBuffer<SinglePlayerAStarPathNode> path)
        {
            // 删除方向不变的中间点，让移动系统少做无意义的 waypoint 切换。
            var index = 1;
            while (index < path.Length - 1)
            {
                var previous = path[index - 1].Cell;
                var current = path[index].Cell;
                var next = path[index + 1].Cell;
                var firstDirection = math.sign(current - previous);
                var secondDirection = math.sign(next - current);
                
                //如果方向相同就移除
                if (firstDirection.Equals(secondDirection))
                {
                    path.RemoveAt(index);
                    continue;
                }

                index++;
            }
        }

        private static int ToIndex(in SinglePlayerAStarGridState grid, int2 cell)
        {
            // 二维 (x,y) 转换为行优先的一维数组下标。
            return cell.y * grid.Width + cell.x;
        }

        private static int2 ToCell(in SinglePlayerAStarGridState grid, int index)
        {
            // 一维下标除以宽度得到行，取模得到列。
            return new int2(index % grid.Width, index / grid.Width);
        }
    }
}
