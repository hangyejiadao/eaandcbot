using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.RequestLogs;
using OpenOrders.Application.Services;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Infrastructure.Persistence.Repositories;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>验证请求日志的 TraceId 关联、JSON 异常持久化、参数脱敏和精确查询行为。</summary>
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
                throw new InvalidOperationException("测试异常 token=private-error-value", new ArgumentException("内部异常"));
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
        Assert.Equal(context.TraceIdentifier, log.TraceId);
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
            using JsonDocument exceptionJson = JsonDocument.Parse(log.ExceptionJson!);
            Assert.Equal(typeof(InvalidOperationException).FullName, exceptionJson.RootElement.GetProperty("type").GetString());
            Assert.DoesNotContain("private-error-value", exceptionJson.RootElement.GetProperty("message").GetString());
            JsonElement inner = Assert.Single(exceptionJson.RootElement.GetProperty("innerExceptions").EnumerateArray());
            Assert.Equal(typeof(ArgumentException).FullName, inner.GetProperty("type").GetString());
        }
        if (handled)
        {
            Assert.Equal("ValidationError", log.ExceptionType);
            Assert.Contains("测试参数错误", log.ExceptionMessage);
            Assert.DoesNotContain("private-handled-value", log.ExceptionMessage);
            Assert.Null(log.ExceptionStackTrace);
            Assert.Null(log.ExceptionJson);
        }
    }

    /// <summary>验证请求日志查询只返回 TraceId 精确匹配的记录，并支持空条件分页。</summary>
    /// <returns>查询验证任务。</returns>
    [Fact]
    public async Task FiltersByExactTraceId()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddDbContext<OpenOrdersDbContext>(options => options.UseSqlite(connection));
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();
        await database.Database.EnsureCreatedAsync();
        database.RequestLogs.AddRange(
            new RequestLog { CreatedUtc = DateTime.UtcNow, TraceId = "trace-match", Method = "GET", Path = "/match" },
            new RequestLog { CreatedUtc = DateTime.UtcNow, TraceId = "trace-other", Method = "GET", Path = "/other" });
        await database.SaveChangesAsync();
        var service = new RequestLogQueryService(new RequestLogRepository(database));
        var page = await service.GetPageAsync(null, " trace-match ", null, false, 1, 50, CancellationToken.None);
        RequestLogDto item = Assert.Single(page.Items);
        Assert.Equal("/match", item.Path);
        Assert.Equal("trace-match", item.TraceId);
    }
}