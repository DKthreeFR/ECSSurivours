using Fantasy.Entitas;

namespace Fantasy;

/// <summary>
/// 挂载在 Gate Scene 上的房间注册表。
/// 它是当前单进程服务端的房间状态唯一来源；服务端进程结束时，其中的内存房间也会自然消失。
/// </summary>
public sealed class RoomManagerComponent : Entity
{
    /// <summary>
    /// 房间允许创建的最小人数。单人房间也可以直接进入角色选择和游戏。
    /// </summary>
    public const int MinPlayerCount = 1;

    /// <summary>房间允许创建的最大人数；服务端以此值作为最终权威上限。</summary>
    public const int MaxPlayerCount = 8;

    public static bool IsValidPlayerCount(int count) =>
        count >= MinPlayerCount && count <= MaxPlayerCount;

    /// <summary>
    /// 大厅允许展示的房间名称最大字符数。
    /// 限制在服务端执行，避免不同客户端各自使用不同规则，也避免异常长文本进入网络与日志。
    /// </summary>
    public const int MaxRoomNameLength = 24;

    /// <summary>
    /// 以服务器生成的 RoomId 查找房间。
    /// </summary>
    public readonly Dictionary<long, Room> Rooms = new();

    /// <summary>
    /// 以当前连接的 SessionId 查找玩家所在房间。
    /// 这使服务端能拒绝同一个连接重复创建房间；之后处理输入时也会从这里反查身份，而非相信客户端自报的 RoomPlayerId。
    /// </summary>
    public readonly Dictionary<long, long> RoomIdsBySessionId = new();

}
