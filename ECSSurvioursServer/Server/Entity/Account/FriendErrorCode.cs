namespace Fantasy;

/// <summary>好友和聊天请求的业务错误码。</summary>
public static class FriendErrorCode
{
    public const uint TargetNotFound = 20001;
    public const uint AlreadyFriend = 20002;
    public const uint RequestExists = 20003;
    public const uint CannotAddSelf = 20004;
    public const uint FriendNotFound = 20005;
    public const uint NotFriend = 20006;
    public const uint TargetOffline = 20007;
    public const uint RoomRequired = 20008;
    public const uint TargetInRoom = 20009;
    public const uint ChatEmpty = 20010;
}
