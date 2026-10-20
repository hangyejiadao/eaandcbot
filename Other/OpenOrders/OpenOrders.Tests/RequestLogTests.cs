using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Infrastructure.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证请求日志的持久化、参数脱敏和异常处理行为。</summary>
public sealed class RequestLogTests
{
    /// <summary>覆盖正常、未处理及已处理失败，确保正文可重复读取且密码、配对码和错误说明中的凭证均脱敏。</summary>
    /// <param name="throws">是否模拟业务异常。</param>
    /// <param name="handled">是否模拟页面捕获并主动报告的错误。</param>
    /// <returns>测试执行任务。</returns>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task RecordsParametersAndExceptions(bool throws, bool handled)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddDbContext<OpenOrdersDbContext>(options => options.UseSqlite(connection));
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();
        await database.Database.EnsureCreatedAsync();
        var context = new DefaultHttpContext();
        context.RequestServices = scope.ServiceProvider;
        context.Request.Method = "POST";
        context.Request.Path = "/test";
        context.Request.QueryString = new QueryString("?symbol=EURUSD&token=private-query-value&verify_code=829170&qrcode=private-qr-value");
        context.Request.ContentType = "application/json";
        var body = "{\"symbol\":\"EURUSD\",\"nested\":{\"Password\":\"private-body-value\",\"verifyCode\":\"436208\"}}";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        context.Request.ContentLength = context.Request.Body.Length;
        var middleware = new RequestLogMiddleware(async http =>
        {
            using var reader = new StreamReader(http.Request.Body);
            Assert.Equal(body, await reader.ReadToEndAsync());
            if (throws)
            {
                throw new InvalidOperationException("测试异常 token=private-error-value");
            }
            if (handled)
            {
                http.Features.Set(new HandledRequestError("ValidationError", "测试参数错误 token=private-handled-value"));
            }
            http.Response.StatusCode = handled ? 400 : 201;
        }, NullLogger<RequestLogMiddleware>.Instance);
        if (throws)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => middleware.InvokeAsync(context));
        }
        else
        {
            await middleware.InvokeAsync(context);
        }
        var log = await database.RequestLogs.SingleAsync();
        Assert.Equal("POST", log.Method);
        Assert.Equal("/test", log.Path);
        Assert.Equal(throws ? 500 : handled ? 400 : 201, log.StatusCode);
        Assert.Contains("EURUSD", log.Parameters);
        Assert.DoesNotContain("private-query-value", log.Parameters);
        Assert.DoesNotContain("private-body-value", log.Parameters);
        Assert.DoesNotContain("829170", log.Parameters);
        Assert.DoesNotContain("436208", log.Parameters);
        Assert.DoesNotContain("private-qr-value", log.Parameters);
        if (throws)
        {
            Assert.Equal(typeof(InvalidOperationException).FullName, log.ExceptionType);
            Assert.Contains("测试异常", log.ExceptionMessage);
            Assert.DoesNotContain("private-error-value", log.ExceptionMessage);
            Assert.NotEmpty(log.ExceptionStackTrace!);
        }
        if (handled)
        {
            Assert.Equal("ValidationError", log.ExceptionType);
            Assert.Contains("测试参数错误", log.ExceptionMessage);
            Assert.DoesNotContain("private-handled-value", log.ExceptionMessage);
            Assert.Null(log.ExceptionStackTrace);
        }
    }
}
