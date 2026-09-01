// NativeArray、BlobBuilder 等原生容器，用于构建可被 Job 读取的地图数据。
using Unity.Collections;
// ISystem、Entity 和 ComponentType，组成 ECS 系统和网格单例实体。
using Unity.Entities;
// float3、math.floor 和 math.ceil 等数学运算。
using Unity.Mathematics;
// SceneSystemGroup：等待场景/SubScene 相关实体系统完成后再构建网格。
using Unity.Scenes;
// Vector3 与 Unity 的日志 API。
using UnityEngine;
// CalculateTriangulation、SamplePosition：读取已经烘焙的 NavMesh。
using UnityEngine.AI;

/// <summary>
/// 把当前场景中已经烘焙好的 Unity NavMesh 采样成二维网格。只执行一次
///
/// 这一步只是建立 A* 可以使用的地图数据，不会移动任何敌人。
/// 后续服务端也可以使用同样的网格格式，而不需要读取 Unity NavMesh。
/// </summary>
[UpdateInGroup(typeof(SceneSystemGroup), OrderLast = true)]
public partial struct SinglePlayerAStarGridSystem : ISystem
{
    // 网格越细，路线越精确，但格子数量和 A* 搜索成本也会增加。
    private const float CellSize = 1f;
    // 采样半径小于一个格子，避免障碍物内部因为“离边缘较近”被误判成可走。
    private const float SampleDistance = CellSize * 0.45f;
    // 当前地图烘焙范围约为 501 x 501，512 可以覆盖它，同时避免误把异常超大地图直接采样。
    private const int MaxGridSide = 512;

    private Entity stateEntity;
    private BlobAssetReference<SinglePlayerAStarGridBlob> gridBlob;
    private bool hasBuilt;
    private bool loggedNetworkSkip;
    private bool loggedWaitingForNavMesh;
    private bool loggedGridTooLarge;

    public void OnCreate(ref SystemState state)
    {
        // 系统可能比 SubScene 更早创建，所以这里不立即读取 NavMesh。
        // Entity.Null 表示当前还没有创建网格状态实体。
        stateEntity = Entity.Null;
        // false 表示本系统还需要等待并构建网格。
        hasBuilt = false;
        // 以下三个标志只用于避免同一条等待/错误日志每帧刷屏。
        loggedNetworkSkip = false;
        loggedWaitingForNavMesh = false;
        loggedGridTooLarge = false;
        Debug.Log("[SinglePlayerAStar] 系统已创建，等待 NavMesh 数据。");
    }

    public void OnUpdate(ref SystemState state)
    {
        // 联机对局由服务端决定敌人位置，不运行单机导航网格构建。
        // TryGetSingleton 只在 ECS 世界中存在唯一身份实体时返回 true。
        if (SystemAPI.TryGetSingleton<NetworkPlayerIdentity>(out var identity) && identity.IsValid)
        {
            if (!loggedNetworkSkip)
            {
                loggedNetworkSkip = true;
                Debug.Log("[SinglePlayerAStar] 检测到有效联机身份，跳过单机导航网格。");
            }
            return;
        }

        if (hasBuilt)
        {
            // 网格是静态地图数据，一局游戏只构建一次。
            return;
        }

        // 三角化结果只用于获得 NavMesh 的世界范围，不直接作为 A* 邻居数据。
        //这行读取当前已经烘焙好的 NavMesh 三角形数据。
        var triangulation = NavMesh.CalculateTriangulation();
        // SubScene 刚加载时可能还没有顶点；本帧返回，下一帧再次尝试。
        if (triangulation.vertices == null || triangulation.vertices.Length == 0)
        {
            // SubScene 或 NavMeshData 还没有加载完成，下一帧继续等待。
            if (!loggedWaitingForNavMesh)
            {
                loggedWaitingForNavMesh = true;
                Debug.Log("[SinglePlayerAStar] 当前没有可用 NavMesh，等待 SubScene 加载或重新 Bake。");
            }
            return;
        }

        // 先求所有 NavMesh 顶点的最小/最大坐标。
        //会遍历所有 NavMesh 顶点，求出：min = 最小 X、最小 Y、最小 Z max = 最大 X、最大 Y、最大 Z
        if (!TryGetBounds(triangulation.vertices, out var min, out var max))
        {
            Debug.LogWarning("[SinglePlayerAStar] NavMesh 顶点范围无效，暂时无法创建网格。");
            return;
        }

        // 把左下角向下取整到 CellSize网格大小 的整数倍，保证坐标稳定。
        //origin 是网格左下角起点。
        var origin = new float3(math.floor(min.x / CellSize) * CellSize,min.y,math.floor(min.z / CellSize) * CellSize);
        // X 方向格子数至少为 1，+1 用来覆盖边界上的最后一格。求出横向和竖向的网格数量 因为前面已经用TryGetBounds求出了地图的max和min
        //width 对应世界 X 方向
        //height 对应世界 Z 方向
        var width = math.max(1, (int)math.ceil((max.x - origin.x) / CellSize) + 1);
        // Z 方向同理，作为数组的行数。
        var height = math.max(1, (int)math.ceil((max.z - origin.z) / CellSize) + 1);

        if (width > MaxGridSide || height > MaxGridSide)
        {
            // 当前帧不创建网格；只打印一次，避免每帧重复刷屏。
            if (!loggedGridTooLarge)
            {
                loggedGridTooLarge = true;
                Debug.LogError($"[SinglePlayerAStar] 网格过大: {width}x{height}，" +
                               $"请增大 CellSize 或缩小地图（当前上限 {MaxGridSide}）。");
            }
            return;
        }

        // NativeArray 是可变结构体，不能使用 readonly 的 using var 声明，
        // 否则给 walkable[index] 赋值会触发 CS1654。
        // 一维数组按 z * width + x 存放二维网格。
        var walkable = new NativeArray<byte>(width * height, Allocator.Temp);
        // 统计成功采样的数量，只用于最终日志。
        var walkableCount = 0;
        // 地图通常是水平面，使用 NavMesh 高度范围的中间值进行采样。
        var sampleY = (min.y + max.y) * 0.5f;

        // 按 z 行、x 列遍历全部格子，把 NavMesh 的连续表面离散为 0/1 网格。
        for (var z = 0; z < height; z++)
        {
            for (var x = 0; x < width; x++)
            {
                // 计算当前格子的中心世界坐标。计算的是每个各自中心的世界坐标
                var world = new Vector3(origin.x + (x + 0.5f) * CellSize,sampleY, origin.z + (z + 0.5f) * CellSize);
                // 把二维坐标压成 NativeArray 下标。
                var index = z * width + x;
                //整个压成下标来举个例子
                // 假设网格宽度是 4：
// 第 0 行：index 0  1  2  3
// 第 1 行：index 4  5  6  7
// 第 2 行：index 8  9 10 11
//如果坐标是：索引为1行第2列的格子 也就是6
// x = 2
// z = 1
// index = 1*4 + 2 = 6

//当前SampleDistance = 0.45 米
//以当前格子中心为起点，在半径 0.45 米内寻找 NavMesh。

// 如果找到 NavMesh：
// walkable[index] = 1;
// 说明这个格子可以走。
// 如果找不到：
// walkable[index] 保持默认值 0
//out _ 是忽略返回值，只关注是否命中 NavMesh。
                if (NavMesh.SamplePosition(world, out _, SampleDistance, NavMesh.AllAreas))
                {
                    // 采样命中 NavMesh，A* 可以进入这个格子。
                    walkable[index] = 1;
                    walkableCount++;
                }
            }
        }
        //假设地图是 5×4：
// 世界中的网格：
// 1 1 1 0 0
// 1 1 1 0 0
// 1 1 1 1 1
// 1 1 1 1 1
// 采样后得到：
// Walkable 数组：
// 1,1,1,0,0,
// 1,1,1,0,0,
// 1,1,1,1,1,
// 1,1,1,1,1


// Blob 可以理解成：
// Unity ECS 专门用于保存只读结构化数据的一块连续内存。
// 它和普通 C# 类、普通 byte[] 不一样。
// Blob 的特点：- 数据布局连续- 适合 ECS 和 Burst Job- 可以被多个系统共享- 运行时只读，避免多个线程互相修改 - 不需要每个敌人复制一份地图
        // 把网格复制到 BlobAsset，供后续 A* 系统和调试系统只读访问。
        // BlobBuilder 只在构建期间存在，最终得到 Persistent Blob 引用。
        using (var builder = new BlobBuilder(Allocator.Temp))
        {
            // 获取 Blob 根对象，之后给它分配 Walkable 数组。
            ref var root = ref builder.ConstructRoot<SinglePlayerAStarGridBlob>();
            // Blob 数组长度与临时采样数组保持一致。
            var blobWalkable = builder.Allocate(ref root.Walkable, walkable.Length);
            for (var index = 0; index < walkable.Length; index++)
            {
                // 逐元素复制，避免让 Blob 引用即将释放的临时 NativeArray。
                blobWalkable[index] = walkable[index];
            }

            // Persistent 表示它会跨越多帧使用，直到 OnDestroy 手动释放。
            //复制到长期保存的里面
            gridBlob = builder.CreateBlobAssetReference<SinglePlayerAStarGridBlob>(Allocator.Persistent);
        //为什么不能直接保存临时 NativeArray walkable 使用：Allocator.Temp 它只能短时间使用。如果直接让 A* Job 保存它：OnUpdate 结束walkable 被释放 下一帧 Job 访问已经失效的内存
        // 因此流程是： NativeArray 临时采样 复制到 Blob 释放 NativeArray 多个 A* Job 共享 Blob
        }

        // Blob 已经复制完成，临时数组可以释放。
        walkable.Dispose();


        //把Blob写入到ECS世界去 后面的 SinglePlayerAStarPathSystem 就可以通过：SystemAPI.TryGetSingleton<SinglePlayerAStarGridState>(out var grid)拿到这张地图。
        // 这是一个普通 ECS Entity，而不是场景中的 GameObject；其他系统通过单例查询它。
        stateEntity = state.EntityManager.CreateEntity(
            ComponentType.ReadWrite<SinglePlayerAStarGridState>());
        // 把网格元数据和 Blob 引用写到单例 Entity，供 PathSystem/DebugView 查询。
        state.EntityManager.SetComponentData(stateEntity, new SinglePlayerAStarGridState
        {
            CellSize = CellSize,
            Origin = origin,
            Width = width,
            Height = height,
            IsReady = true,
            Data = gridBlob
        });

        hasBuilt = true;
        // 只打印一次，便于确认网格尺寸和可走比例。
        Debug.Log($"[SinglePlayerAStar] 网格已生成: Size={width}x{height}, " +
                  $"Walkable={walkableCount}/{width * height}, CellSize={CellSize:0.##}");
    }

    public void OnDestroy(ref SystemState state)
    {
        // Blob 使用 Persistent 分配器，必须在系统销毁时手动释放。
        if (gridBlob.IsCreated)
        {
            gridBlob.Dispose();
        }

        if (stateEntity != Entity.Null && state.EntityManager.Exists(stateEntity))
        {
            // 仅销毁本系统创建的状态实体，不影响场景中的其他 ECS 实体。
            state.EntityManager.DestroyEntity(stateEntity);
        }
    }

    //遍历所有 NavMesh 顶点，求出：min = 最小 X、最小 Y、最小 Z max = 最大 X、最大 Y、最大 Z有点求地图边界的味道
    private static bool TryGetBounds(Vector3[] vertices, out float3 min, out float3 max)
    {
        // 用极值初始化，遍历后得到真实包围盒。
        min = new float3(float.MaxValue);
        max = new float3(float.MinValue);

        // 逐点求包围盒，后面用它确定网格 Origin、Width 和 Height。
        foreach (var vertex in vertices)
        {
            min = math.min(min, (float3)vertex);
            max = math.max(max, (float3)vertex);
        }

        return math.all(min <= max) &&
               math.all(math.isfinite(min)) &&
               math.all(math.isfinite(max));
    }
}
