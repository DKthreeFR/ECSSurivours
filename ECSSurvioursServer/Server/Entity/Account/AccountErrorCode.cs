namespace Fantasy;

/// <summary>账号注册/登录的业务错误码。</summary>
public static class AccountErrorCode
{
    public const uint InvalidInput = 11001;
    public const uint AccountAlreadyExists = 11002;
    public const uint AccountNotFound = 11003;
    public const uint WrongPassword = 11004;
    public const uint DatabaseFailure = 11005;
}
