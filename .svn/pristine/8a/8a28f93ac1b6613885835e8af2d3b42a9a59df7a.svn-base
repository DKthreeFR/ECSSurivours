// IComponentData、IBufferElementData 和 BlobAssetReference 的 ECS 类型定义。
using Unity.Entities;
// float3、int2 和 math 工具，分别用于世界坐标与网格坐标计算。
using Unity.Mathematics;

/// <summary>运行时 A* 网格的只读数据，使用 Blob 便于多个 ECS 系统安全读取。</summary>
public struct SinglePlayerAStarGridBlob
{
    // 按 z * Width + x 展平保存。1 表示该格可走，0 表示障碍或 NavMesh 外部。
    public BlobArray<byte> Walkable;
}

/// <summary>
/// 单机 A* 网格的运行状态。
/// 网格本体保存在 BlobAssetReference 中，其他 ECS 系统可以安全只读访问。
/// </summary>
public struct SinglePlayerAStarGridState : IComponentData
{
    // 每个格子对应的世界尺寸，当前由 GridSystem 固定为 1 米。
    public float CellSize;
    // 网格左下角在世界坐标中的位置，用于世界坐标和格子坐标互转。
    public float3 Origin;
    // X、Z 两个方向的格子数量。
    public int Width;
    public int Height;
    // 网格 Blob 是否已经准备好；路径系统会用它作为启动门槛。
    public bool IsReady;
    // 所有敌人共享同一份只读地图，避免每个实体复制一份网格。
    public BlobAssetReference<SinglePlayerAStarGridBlob> Data;
}

/// <summary>
/// 挂在单机敌人实体上的寻路状态。
/// PathSystem 写入路径是否有效和目标格，MoveSystem 消费 PathIndex。
/// </summary>
public struct SinglePlayerAStarAgent : IComponentData
{
    // 当前正在追踪的路径节点下标。
    public int PathIndex;
    // 距离下一次允许重算路径还剩的秒数。
    public float RepathTimer;
    // DynamicBuffer 中是否有可供移动的有效路径。
    public bool HasPath;
    // 上一次请求对应的目标格，用来检测玩家是否已经移动到另一格。
    public int2 TargetCell;
}

/// <summary>
/// 明确标记“使用单机 A* 的敌人”。
/// 旧的直线追踪系统和 A* 系统都通过这个标记分流，避免两个系统同时写移动方向。
/// 普通近战、远程敌人和 Boss 都携带此组件；联机敌人不会进入单机查询。
/// </summary>
public struct SinglePlayerAStarMeleeTag : IComponentData
{
}

/// <summary>一个 A* 路径点，以网格坐标保存，避免每个敌人存一组世界坐标。</summary>
public struct SinglePlayerAStarPathNode : IBufferElementData
{
    // 只保存网格坐标，真正移动时再由 GridUtility 转回世界坐标。
    public int2 Cell;
}

/// <summary>网格坐标与世界坐标之间的转换和查询。</summary>
public static class SinglePlayerAStarGridUtility
{
    // 将世界位置映射到网格整数坐标，A* 搜索只使用这个离散坐标。
    public static int2 WorldToCell(in SinglePlayerAStarGridState grid, float3 position)
    {
        // floor 保证同一格内的世界位置映射到同一个整数坐标。
        var local = (position - grid.Origin) / grid.CellSize;
        return new int2((int)math.floor(local.x), (int)math.floor(local.z));
    }

    public static float3 CellToWorld(in SinglePlayerAStarGridState grid, int2 cell)
    {
        // +0.5 取格子中心，避免敌人沿格子边缘行走。
        return new float3(
            grid.Origin.x + (cell.x + 0.5f) * grid.CellSize,
            grid.Origin.y,
            grid.Origin.z + (cell.y + 0.5f) * grid.CellSize);
    }

    public static bool IsInside(in SinglePlayerAStarGridState grid, int2 cell)
    {
        // 先做边界检查，后续才能安全访问 BlobArray 下标。
        return cell.x >= 0 && cell.y >= 0 &&
               cell.x < grid.Width && cell.y < grid.Height;
    }

    public static bool IsWalkable(in SinglePlayerAStarGridState grid, int2 cell)
    {
        // 短路求值保证越界时不会访问 Walkable 数组。
        return IsInside(grid, cell) &&
               grid.Data.IsCreated &&
               grid.Data.Value.Walkable[cell.y * grid.Width + cell.x] != 0;
    }

    /// <summary>
    /// 把一个可能落在障碍物上的格子投影到附近可走格。
    /// 返回 false 表示搜索半径内没有可走格，调用方应保留原始坐标并记录诊断信息。
    /// </summary>
    public static bool TryFindNearestWalkable(in SinglePlayerAStarGridState grid,
        int2 source, int radius, out int2 result)
    {
        if (IsWalkable(grid, source))
        {
            result = source;
            return true;
        }

        var searchRadius = math.max(0, radius);
        for (var currentRadius = 1; currentRadius <= searchRadius; currentRadius++)
        {
            for (var y = -currentRadius; y <= currentRadius; y++)
            {
                for (var x = -currentRadius; x <= currentRadius; x++)
                {
                    var candidate = source + new int2(x, y);
                    if (IsWalkable(grid, candidate))
                    {
                        result = candidate;
                        return true;
                    }
                }
            }
        }

        result = default;
        return false;
    }
}
