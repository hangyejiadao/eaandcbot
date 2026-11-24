using OpenOrders.Application.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证日志 MCP 设置入口：令牌生成的长度、字符集与随机性。</summary>
public sealed class LogMcpSettingsTests
{
    /// <summary>生成的令牌应为 64 个小写十六进制字符（32 字节随机数），且不超过数据库的 128 字符上限。</summary>
    [Fact]
    public void GenerateTokenReturnsSixtyFourHexCharacters()
    {
        string token = LogMcpSettings.GenerateToken();
        Assert.Equal(64, token.Length);
        Assert.True(token.Length <= 128);
        Assert.All(token, character => Assert.True(Uri.IsHexDigit(character) && !char.IsUpper(character)));
    }

    /// <summary>连续两次生成的令牌应不相同，保证每次换令牌都真正换新。</summary>
    [Fact]
    public void GenerateTokenReturnsDifferentValues()
    {
        string first = LogMcpSettings.GenerateToken();
        string second = LogMcpSettings.GenerateToken();
        Assert.NotEqual(first, second);
    }
}
