namespace Fantasy;

/// <summary>
/// V1 房间 RPC 的业务错误码。
/// 0 由 Fantasy 表示成功；从 10001 起的值属于本项目的可预期业务失败，而不是服务器异常。
/// </summary>
public static class RoomErrorCode
{
    /// <summary>请求的房间名称为空、过长或含有控制字符。</summary>
    public const uint InvalidRoomName = 10001;

    /// <summary>请求的人数不在服务端允许的范围内（当前为 1～8 人）。</summary>
    public const uint UnsupportedMaxPlayerCount = 10002;

    /// <summary>当前 Session 已经在一个房间中，不能再次创建新房间。</summary>
    public const uint AlreadyInRoom = 10003;

    /// <summary>请求加入的房间不存在，可能是房间已销毁或客户端使用了过期 ID。</summary>
    public const uint RoomNotFound = 10004;

    /// <summary>请求加入的房间已经达到服务端确认的人数上限。</summary>
    public const uint RoomFull = 10005;

    /// <summary>当前连接不属于有效房间，不能开始游戏。</summary>
    public const uint NotInRoom = 10006;

    /// <summary>只有房主可以发起开始游戏请求。</summary>
    public const uint NotOwner = 10007;

    /// <summary>房间内仍有成员没有准备。</summary>
    public const uint NotAllReady = 10008;

    /// <summary>房间已经进入游戏中状态，不能重复开始或加入新成员。</summary>
    public const uint AlreadyStarted = 10009;

    /// <summary>当前操作不处于角色和武器选择阶段。</summary>
    public const uint NotSelecting = 10010;

    /// <summary>提交的角色或武器 ID 不在服务端允许的 V1 配置中。</summary>
    public const uint InvalidLoadout = 10011;

    /// <summary>成员尚未选择完整的角色和武器配置。</summary>
    public const uint LoadoutNotSelected = 10012;

    /// <summary>除房主外仍有成员没有确认角色和武器配置。</summary>
    public const uint NotAllLoadoutReady = 10013;

    /// <summary>当前房间还没有进入属性结算阶段。</summary>
    public const uint UpgradeNotOpen = 10014;

    /// <summary>提交的属性卡不属于服务端发给当前成员的选项。</summary>
    public const uint InvalidUpgradeCard = 10015;

    /// <summary>当前成员已经完成本轮属性选择。</summary>
    public const uint UpgradeAlreadySelected = 10016;

    /// <summary>当前房间还没有进入商店阶段。</summary>
    public const uint ShopNotOpen = 10017;

    /// <summary>提交的商店卡不属于服务端发给当前成员的选项。</summary>
    public const uint InvalidShopCard = 10018;

    /// <summary>当前成员金币不足以购买该卡。</summary>
    public const uint NotEnoughGold = 10019;

    /// <summary>当前连接已不在房间中，无法执行离开操作。</summary>
    public const uint LeaveRoomFailed = 10020;

    /// <summary>服务端波次配置缺失或校验失败，当前不能开始对局。</summary>
    public const uint WaveConfigUnavailable = 10021;
}
