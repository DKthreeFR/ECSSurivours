namespace Fantasy;

/// <summary>
/// Unity 编辑器导出的导航网格文件格式。
/// Walkable 按 z * Width + x 展平：1 表示可走，0 表示障碍或地图外。
/// </summary>
public sealed class NavigationGridFile
{
    /// <summary>文件格式版本，服务端据此拒绝不兼容的旧文件。</summary>
    public int Version { get; set; }
    /// <summary>每个网格格子的世界尺寸。</summary>
    public float CellSize { get; set; }
    /// <summary>网格左下角在世界坐标中的位置。</summary>
    public float OriginX { get; set; }
    public float OriginY { get; set; }
    public float OriginZ { get; set; }
    /// <summary>网格在 X 和 Z 方向的格子数量。</summary>
    public int Width { get; set; }
    public int Height { get; set; }
    /// <summary>
    /// 按 z * Width + x 展平的可走标记。
    /// 导出的 JSON 是普通的 0/1 数字数组，不能声明为 byte[]（System.Text.Json 会把 byte[] 当 Base64 读取）。
    /// </summary>
    public int[]? Walkable { get; set; }
}
