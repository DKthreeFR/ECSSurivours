using System;
using System.IO;
using UnityEngine;
using UnityEngine.AI;

#if UNITY_EDITOR
using UnityEditor;

/// <summary>
/// 将当前 Unity NavMesh 采样为服务端可以读取的二维网格。
/// 菜单：Tools/Navigation/Export Multiplayer AStar Grid
/// </summary>
public static class MultiplayerNavigationGridExporter
{
    // 网格边长。服务端必须使用和客户端相同的尺寸，坐标才能对应。
    private const float CellSize = 1f;
    // 只在格子中心附近采样，避免障碍边缘被误判为可走。
    private const float SampleDistance = CellSize * 0.45f;
    // 防止地图过大导致导出时间和服务端寻路成本失控。
    private const int MaxGridSide = 512;

    // 导出到服务端 Hotfix 项目，并由 Main.csproj 在构建时复制到运行目录。
    private static string OutputPath => Path.Combine(
        Directory.GetParent(Application.dataPath)!.FullName,
        "ECSSurvioursServer", "Server", "Hotfix", "Navigation", "NavigationGrid.json");

    [MenuItem("Tools/Navigation/Export Multiplayer AStar Grid")]
    public static void Export()
    {
        // 读取当前打开场景已经 Bake 好的 NavMesh 三角形。
        var triangulation = NavMesh.CalculateTriangulation();
        if (triangulation.vertices == null || triangulation.vertices.Length == 0)
        {
            Debug.LogError("[MultiplayerAStar] 没有找到已烘焙的 NavMesh，请先打开地图并 Bake。\n" +
                           "需要导出的场景必须处于打开状态。 ");
            return;
        }

        if (!TryGetBounds(triangulation.vertices, out var min, out var max))
        {
            Debug.LogError("[MultiplayerAStar] NavMesh 顶点范围无效，无法导出网格。");
            return;
        }

        // 用 NavMesh 包围盒计算网格起点和宽高。
        var originX = Mathf.Floor(min.x / CellSize) * CellSize;
        var originY = min.y;
        var originZ = Mathf.Floor(min.z / CellSize) * CellSize;
        var width = Mathf.Max(1, Mathf.CeilToInt((max.x - originX) / CellSize) + 1);
        var height = Mathf.Max(1, Mathf.CeilToInt((max.z - originZ) / CellSize) + 1);

        if (width > MaxGridSide || height > MaxGridSide)
        {
            Debug.LogError($"[MultiplayerAStar] 网格过大: {width}x{height}，" +
                           $"请增大 CellSize 或缩小地图（当前上限 {MaxGridSide}）。");
            return;
        }

        // 一维数组按 z * width + x 保存二维网格；1=可走，0=不可走。
        var walkable = new byte[width * height];
        var walkableCount = 0;
        // 当前地图按水平面处理，所有采样点共用 NavMesh 高度中间值。
        var sampleY = (min.y + max.y) * 0.5f;
        for (var z = 0; z < height; z++)
        {
            for (var x = 0; x < width; x++)
            {
                var world = new Vector3(
                    originX + (x + 0.5f) * CellSize,
                    sampleY,
                    originZ + (z + 0.5f) * CellSize);
                // 先采样格子中心，再把二维坐标转成数组下标。
                var index = z * width + x;
                if (NavMesh.SamplePosition(world, out _, SampleDistance, NavMesh.AllAreas))
                {
                    walkable[index] = 1;
                    walkableCount++;
                }
            }
        }

        // 将网格元数据和采样结果写入服务端约定的 JSON 格式。
        var data = new MultiplayerNavigationGridFile
        {
            Version = 1,
            CellSize = CellSize,
            OriginX = originX,
            OriginY = originY,
            OriginZ = originZ,
            Width = width,
            Height = height,
            Walkable = walkable
        };

        var directory = Path.GetDirectoryName(OutputPath)!;
        // 首次导出时目录可能不存在，所以先创建目录。
        Directory.CreateDirectory(directory);
        File.WriteAllText(OutputPath, JsonUtility.ToJson(data, true));
        AssetDatabase.Refresh();

        Debug.Log($"[MultiplayerAStar] 网格已导出: Size={width}x{height}, " +
                  $"Walkable={walkableCount}/{width * height}, CellSize={CellSize:0.##}\n" +
                  $"File={OutputPath}");
    }

    // 计算所有 NavMesh 顶点的包围盒，确定需要采样的地图范围。
    private static bool TryGetBounds(Vector3[] vertices, out Vector3 min, out Vector3 max)
    {
        min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        foreach (var vertex in vertices)
        {
            min = Vector3.Min(min, vertex);
            max = Vector3.Max(max, vertex);
        }

        return min.x <= max.x && min.y <= max.y && min.z <= max.z;
    }

    [Serializable]
    private sealed class MultiplayerNavigationGridFile
    {
        // Version 方便以后升级文件格式时做兼容判断。
        public int Version;
        // 以下字段描述网格与世界坐标的对应关系。
        public float CellSize;
        public float OriginX;
        public float OriginY;
        public float OriginZ;
        public int Width;
        public int Height;
        // 按 z * Width + x 展平保存的可走标记。
        public byte[] Walkable = Array.Empty<byte>();
    }
}
#endif
