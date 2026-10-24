using System.Security.Cryptography;

namespace OpenOrders.Application.Security;

/// <summary>使用 PBKDF2-SHA256 对登录密码做加盐哈希与恒定时间校验，哈希串自带算法参数以便后续升级。</summary>
public static class PasswordHasher
{
    /// <summary>哈希串的算法标识段，写入每个生成的哈希以便区分参数版本。</summary>
    private const string AlgorithmMarker = "PBKDF2-SHA256";

    /// <summary>派生子密钥时使用的迭代次数。</summary>
    private const int Iterations = 100_000;

    /// <summary>随机盐的字节长度。</summary>
    private const int SaltSize = 16;

    /// <summary>派生子密钥的字节长度。</summary>
    private const int KeySize = 32;

    /// <summary>为明文密码生成一个带随机盐的 PBKDF2 哈希串。</summary>
    /// <param name="password">待哈希的明文密码。</param>
    /// <returns>形如“算法.迭代次数.盐.子密钥”的 Base64 组合字符串。</returns>
    public static string HashPassword(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        return string.Join('.', AlgorithmMarker, Iterations, Convert.ToBase64String(salt), Convert.ToBase64String(key));
    }

    /// <summary>校验明文密码是否与已保存的哈希串匹配，格式损坏时返回不匹配。</summary>
    /// <param name="password">用户提交的明文密码。</param>
    /// <param name="passwordHash">账户保存的哈希串。</param>
    /// <returns>密码正确且哈希格式有效时为 true。</returns>
    public static bool VerifyPassword(string password, string passwordHash)
    {
        string[] parts = passwordHash.Split('.');
        if (parts.Length != 4 || parts[0] != AlgorithmMarker || !int.TryParse(parts[1], out int iterations) || iterations <= 0)
        {
            return false;
        }

        byte[] salt;
        byte[] expected;
        try
        {
            salt = Convert.FromBase64String(parts[2]);
            expected = Convert.FromBase64String(parts[3]);
        }
        catch (FormatException)
        {
            return false;
        }

        byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
