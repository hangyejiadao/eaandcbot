using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证 EA WebSocket 消息成帧约定与网站侧客户端服务在无连接时的失败行为，不需要真实 EA 参与。</summary>
public sealed class EaWebSocketClientServiceTests
{
    /// <summary>成帧后再拆帧应能还原请求编号与正文，正文中的换行保持不变。</summary>
    [Fact]
    public void MessageCodecRoundTripsIdAndPayload()
    {
        string encoded = EaWsMessage.Encode("abc123", "/api/Buy?Symbol=XAUUSD\n第二行");

        bool decoded = EaWsMessage.TryDecode(encoded, out string requestId, out string payload);

        Assert.True(decoded);
        Assert.Equal("abc123", requestId);
        Assert.Equal("/api/Buy?Symbol=XAUUSD\n第二行", payload);
    }

    /// <summary>没有换行、编号为空或整段为空的消息不成帧。</summary>
    /// <param name="text">待拆帧的文本。</param>
    [Theory]
    [InlineData("")]
    [InlineData("没有换行的纯文本")]
    [InlineData("\n只有正文没有编号")]
    public void MessageCodecRejectsUnframedText(string text)
    {
        bool decoded = EaWsMessage.TryDecode(text, out _, out _);

        Assert.False(decoded);
    }

    /// <summary>尚未连接 EA 时经客户端服务发送请求立即以 InvalidOperationException 失败，而不是挂起等待。</summary>
    /// <returns>异步测试任务。</returns>
    [Fact]
    public async Task SendRequestThrowsWhenEaNotConnected()
    {
        var client = new EaWebSocketClientService(NullLogger<EaWebSocketClientService>.Instance);

        Assert.False(client.IsConnected);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.SendRequestAsync("/api/Buy?Symbol=XAUUSD", TimeSpan.FromSeconds(5), CancellationToken.None));
    }
}
