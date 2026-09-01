using System.Text.Json;

namespace Fantasy;

/// <summary>
/// 服务端只读导航网格。它不依赖 Unity/NavMesh，后续 A* 会直接查询这个类。
/// </summary>
public sealed class NavigationGrid
{
    private NavigationGrid(float cellSize, float originX, float originY, float originZ,
        int width, int height, byte[] walkable)
    {
        CellSize = cellSize;
        OriginX = originX;
        OriginY = originY;
        OriginZ = originZ;
        Width = width;
        Height = height;
        Walkable = walkable;
    }

    /// <summary>一个格子对应多少世界单位。</summary>
    public float CellSize { get; }
    /// <summary>网格原点，用于世界坐标和格子坐标互转。</summary>
    public float OriginX { get; }
    public float OriginY { get; }
    public float OriginZ { get; }
    /// <summary>网格宽高和展平后的可走数组。</summary>
    public int Width { get; }
    public int Height { get; }
    public byte[] Walkable { get; }

    /// <summary>用于启动日志的可走格子数量。</summary>
    public int WalkableCount => Walkable.Count(value => value != 0);

    /// <summary>从服务端运行目录读取并校验网格；文件不存在或损坏时返回 null。</summary>
    public static NavigationGrid? Load(string path)
    {
        if (!File.Exists(path))
        {
            Log.Warning($"[MultiplayerAStar] 导航网格不存在: {path}");
            return null;
        }

        try
        {
            var json = File.ReadAllText(path);
            var file = JsonSerializer.Deserialize<NavigationGridFile>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (file == null || file.Version != 1 || file.Walkable == null ||
                file.Width <= 0 || file.Height <= 0 ||
                file.Walkable.Length != file.Width * file.Height ||
                !float.IsFinite(file.CellSize) || file.CellSize <= 0f)
            {
                Log.Error($"[MultiplayerAStar] 导航网格格式无效: {path}");
                return null;
            }

            // 把 JSON 的 0/1 数字转换成服务端内部紧凑的 byte 数组。
            var walkable = new byte[file.Walkable.Length];
            for (var index = 0; index < file.Walkable.Length; index++)
            {
                var value = file.Walkable[index];
                if (value is not (0 or 1))
                {
                    Log.Error($"[MultiplayerAStar] 导航网格可走值无效: Index={index}, Value={value}");
                    return null;
                }

                walkable[index] = (byte)value;
            }

            var grid = new NavigationGrid(file.CellSize, file.OriginX, file.OriginY,
                file.OriginZ, file.Width, file.Height, walkable);
            Log.Info($"[MultiplayerAStar] 网格已加载: Size={grid.Width}x{grid.Height}, " +
                     $"Walkable={grid.WalkableCount}/{grid.Walkable.Length}, " +
                     $"CellSize={grid.CellSize:0.##}, File={path}");
            return grid;
        }
        catch (Exception exception)
        {
            Log.Error($"[MultiplayerAStar] 读取导航网格失败: {path}, Error={exception.Message}");
            return null;
        }
    }

    /// <summary>判断格子是否在地图范围内。</summary>
    public bool IsInside(int x, int z) => x >= 0 && z >= 0 && x < Width && z < Height;

    /// <summary>判断格子是否可被 A* 进入。</summary>
    public bool IsWalkable(int x, int z) => IsInside(x, z) && Walkable[z * Width + x] != 0;

    /// <summary>把服务端世界坐标映射为网格坐标。</summary>
    public (int X, int Z) WorldToCell(float x, float z) =>
        ((int)MathF.Floor((x - OriginX) / CellSize),
         (int)MathF.Floor((z - OriginZ) / CellSize));

    /// <summary>把网格坐标转换为格子中心的世界坐标。</summary>
    public (float X, float Y, float Z) CellToWorld(int x, int z) =>
        (OriginX + (x + 0.5f) * CellSize, OriginY, OriginZ + (z + 0.5f) * CellSize);
}

/// <summary>整个服务端进程共享一份静态导航网格，避免每个房间重复读取文件。</summary>
public static class NavigationGridStore
{
    // 所有房间共用同一张静态地图，避免重复读文件。
    public static NavigationGrid? Current { get; set; }
}
