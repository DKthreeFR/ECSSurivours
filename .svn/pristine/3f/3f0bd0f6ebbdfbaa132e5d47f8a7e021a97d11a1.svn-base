namespace Fantasy;

/// <summary>账号输入规则集中定义，客户端提示可以与之保持一致，但服务端规则始终优先。</summary>
public static class AccountRules
{
    public const int MinAccountNameLength = 3;
    public const int MaxAccountNameLength = 24;
    public const int MinUserNameLength = 1;
    public const int MaxUserNameLength = 24;
    public const int MinPasswordLength = 6;
    public const int MaxPasswordLength = 64;

    public static bool IsValidAccountName(string value) =>
        value.Length >= MinAccountNameLength && value.Length <= MaxAccountNameLength;

    public static bool IsValidUserName(string value) =>
        value.Length >= MinUserNameLength && value.Length <= MaxUserNameLength;

    public static bool IsValidPassword(string value) =>
        value.Length >= MinPasswordLength && value.Length <= MaxPasswordLength;
}
