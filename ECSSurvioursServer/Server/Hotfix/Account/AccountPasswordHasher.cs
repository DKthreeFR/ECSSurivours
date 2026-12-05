using System;
using System.Security.Cryptography;

namespace Fantasy;

/// <summary>PBKDF2-SHA256 密码哈希。每个账号使用独立随机 Salt。</summary>
public static class AccountPasswordHasher
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 120_000;
    
    //密码哈希方法 相当于加密
    public static (string Hash, string Salt) Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations,
            HashAlgorithmName.SHA256, HashSize);
        return (Convert.ToBase64String(hash), Convert.ToBase64String(salt));
    }
    // 密码验证方法 相当于解密
    public static bool Verify(string password, string encodedHash, string encodedSalt)
    {
        try
        {
            var salt = Convert.FromBase64String(encodedSalt);
            var expected = Convert.FromBase64String(encodedHash);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations,
                HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
