using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.Services;
using OpenOrders.Application.TradeOrders;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using OpenOrders.Pages;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>使用本地图片、真实 SQLite 和图床替身验证全部截图补传及详情展示。</summary>
public sealed class TradeOrderScreenshotTests
{
    /// <summary>中间周期上传失败不阻断后续图片；重试只上传缺失周期并保留已有地址。</summary>
    /// <returns>上传、故障恢复及持久化验证任务。</returns>
    [Fact]
    public async Task UploadsEveryScreenshotAndRetriesOnlyFailures()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("openorders-screenshots-");
        try
        {
            await using var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(connection).Options;
            await using var database = new OpenOrdersDbContext(options);
            await database.Database.EnsureCreatedAsync();
            var paths = new Dictionary<string, string>();
            foreach (string timeframe in new[] { "H1", "H4", "D1" })
            {
                string path = Path.Combine(directory.FullName, timeframe + ".png");
                await File.WriteAllBytesAsync(path, TestImageFactory.CreatePng());
                paths[timeframe] = path;
            }

            string corruptPath = Path.Combine(directory.FullName, "M15.png");
            await File.WriteAllBytesAsync(corruptPath, new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            paths["M15"] = corruptPath;

            var record = new TradeOrderRecord
            {
                UserName = "alice",
                ScreenshotPath = paths["H1"],
                ChartScreenshotPathsJson = JsonSerializer.Serialize(paths)
            };
            database.TradeOrderRecords.Add(record);
            await database.SaveChangesAsync();
            database.ChangeTracker.Clear();
            record = await database.TradeOrderRecords.AsNoTracking().SingleAsync();
            using var handler = new ScreenshotUploadHandler();
            using var client = new HttpClient(handler);
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["GitHubImage:Token"] = "test-token",
                ["GitHubImage:Repository"] = "test/images"
            }).Build();
            var service = new TradeOrderScreenshotService(database, new GitHubImageUploader(client, configuration),
                NullLogger<TradeOrderScreenshotService>.Instance);

            Assert.Equal(2, await service.UploadMissingAsync(record, CancellationToken.None));
            Assert.Equal(3, handler.CallCount);
            TradeOrderRecord stored = await database.TradeOrderRecords.AsNoTracking().SingleAsync();
            Dictionary<string, string> firstUrls = TradeOrderScreenshots.ReadMap(stored.ChartScreenshotUrlsJson);
            Assert.Equal(2, firstUrls.Count);
            Assert.Contains("H1", firstUrls.Keys);
            Assert.Contains("D1", firstUrls.Keys);
            Assert.Equal(firstUrls["H1"], stored.ScreenshotUrl);

            await database.TradeOrderRecords.ExecuteUpdateAsync(update => update.SetProperty(item => item.ReviewNotes, "保留复盘备注"));
            Assert.Equal(1, await service.UploadMissingAsync(stored, CancellationToken.None));
            Assert.Equal(4, handler.CallCount);
            stored = await database.TradeOrderRecords.AsNoTracking().SingleAsync();
            Dictionary<string, string> allUrls = TradeOrderScreenshots.ReadMap(stored.ChartScreenshotUrlsJson);
            Assert.Equal(3, allUrls.Count);
            Assert.DoesNotContain("M15", allUrls.Keys);
            Assert.Equal(firstUrls["H1"], allUrls["H1"]);
            Assert.Equal(firstUrls["D1"], allUrls["D1"]);
            Assert.Equal("保留复盘备注", stored.ReviewNotes);
            Assert.Equal(0, await service.UploadMissingAsync(stored, CancellationToken.None));
            Assert.Equal(4, handler.CallCount);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    /// <summary>无法读取的图片保留待重试，旧版地址仍映射到其原周期。</summary>
    /// <returns>缺失文件及旧版字段验证任务。</returns>
    [Fact]
    public async Task MissingFilesRemainPendingAndLegacyUrlIsNotAssignedToAnotherPeriod()
    {
        var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite("Data Source=:memory:").Options;
        await using var database = new OpenOrdersDbContext(options);
        using var handler = new ScreenshotUploadHandler();
        using var client = new HttpClient(handler);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["GitHubImage:Token"] = "test-token",
            ["GitHubImage:Repository"] = "test/images"
        }).Build();
        var record = new TradeOrderRecord
        {
            ScreenshotPath = "missing-h1.png",
            ScreenshotUrl = "https://example.com/h1.png",
            ChartScreenshotPathsJson = "{\"H1\":\"missing-h1.png\",\"H4\":\"missing-h4.png\"}"
        };
        var service = new TradeOrderScreenshotService(database, new GitHubImageUploader(client, configuration),
            NullLogger<TradeOrderScreenshotService>.Instance);
        Assert.Equal(0, await service.UploadMissingAsync(record, CancellationToken.None));
        Assert.Equal(0, handler.CallCount);
        Assert.Equal("https://example.com/h1.png", record.ScreenshotUrl);
    }

    /// <summary>兼容大小写、全部标准周期、旧版键以及路径中的等号。</summary>
    [Fact]
    public void ExtractsAllChartPeriodsAndRecoversHistoricalPaths()
    {
        Dictionary<string, string> paths = TradeOrderScreenshots.GetPaths("broken json", "legacy.png",
            "OK;screenshoth4=C:\\charts\\a=b.png;ScreenshotD1=daily.png;ScreenshotM15=quarter.png;ScreenshotW1=week.png;Other=value");
        Assert.Equal(5, paths.Count);
        Assert.Equal("C:\\charts\\a=b.png", paths["H4"]);
        Assert.Equal("legacy.png", paths["H1"]);
        Assert.Contains("M15", paths.Keys);
        Assert.Contains("W1", paths.Keys);
        Assert.Single(TradeOrderScreenshots.ExtractPaths("OK;ScreenshotPath=old.png"));
        Assert.Empty(TradeOrderScreenshots.ReadMap("[1,2,3]"));
        Assert.Empty(TradeOrderScreenshots.ReadMap("{\"H1\":null,\"H4\":3}"));
    }

    /// <summary>详情页展示多周期及旧版图片，过滤危险协议，自动更新不暴露本地路径。</summary>
    /// <returns>页面模型和自动更新接口验证任务。</returns>
    [Fact]
    public async Task DetailsShowSafeImagesAndPendingPeriodsWithoutLeakingPaths()
    {
        var record = new TradeOrderRecordDto
        {
            Id = 42,
            Symbol = "TEST",
            ChartScreenshotUrlsJson = "{\"H4\":\"https://example.com/h4.png\",\"D1\":\"javascript:alert(1)\",\"M15\":\"file:///C:/private.png\"}",
            ChartScreenshotPathsJson = "{\"H1\":\"C:\\\\private-h1.png\",\"H4\":\"C:\\\\private-h4.png\",\"D1\":\"C:\\\\private-d1.png\"}",
            ScreenshotPath = "C:\\private-h1.png",
            ScreenshotUrl = "https://example.com/h1.png"
        };
        using var handler = new DetailsHandler(record);
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], "test"))
        };
        var page = new TradeOrderRecordDetailsModel(new OpenOrdersApiClient(client, new HttpContextAccessor { HttpContext = context }))
        {
            PageContext = new PageContext { HttpContext = context }
        };
        Assert.IsType<PageResult>(await page.OnGetAsync(42, CancellationToken.None));
        Assert.Equal(new[] { "H1", "H4", "D1" }, page.Screenshots.Select(item => item.Timeframe));
        Assert.Equal("https://example.com/h1.png", page.Screenshots[0].Url);
        Assert.Equal("https://example.com/h4.png", page.Screenshots[1].Url);
        Assert.Null(page.Screenshots[2].Url);
        JsonResult result = Assert.IsType<JsonResult>(await page.OnGetScreenshotsAsync(42, CancellationToken.None));
        Assert.DoesNotContain("private", JsonSerializer.Serialize(result.Value));
        Assert.Equal("no-store", context.Response.Headers.CacheControl);
        Assert.IsType<NotFoundResult>(await page.OnGetScreenshotsAsync(99, CancellationToken.None));
        context.User = new ClaimsPrincipal();
        Assert.IsType<UnauthorizedResult>(await page.OnGetScreenshotsAsync(42, CancellationToken.None));
    }

    /// <summary>第二次上传返回失败，其余成功，不连接真实仓库。</summary>
    private sealed class ScreenshotUploadHandler : HttpMessageHandler
    {
        /// <summary>获取用于验证逐张上传和重试去重的调用次数。</summary>
        public int CallCount { get; private set; }

        /// <summary>校验图片 PUT 内容并模拟一次 GitHub 拒绝。</summary>
        /// <param name="request">图床上传请求。</param>
        /// <param name="cancellationToken">取消读取的标记。</param>
        /// <returns>模拟创建成功或禁止访问响应。</returns>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            Assert.Equal(HttpMethod.Put, request.Method);
            Assert.Contains("/repos/test/images/contents/trade-charts/", request.RequestUri!.AbsolutePath);
            string body = await request.Content!.ReadAsStringAsync(cancellationToken);
            using JsonDocument document = JsonDocument.Parse(body);
            byte[] uploaded = Convert.FromBase64String(document.RootElement.GetProperty("content").GetString()!);
            byte[] original = TestImageFactory.CreatePng();
            Assert.True(uploaded.Length < original.Length);
            LosslessImageCompressionTests.AssertEquivalent(original, uploaded);
            return new HttpResponseMessage(CallCount == 2 ? HttpStatusCode.Forbidden : HttpStatusCode.Created);
        }
    }

    /// <summary>模拟已按用户隔离的详情 API。</summary>
    /// <param name="record">允许当前用户读取的记录。</param>
    private sealed class DetailsHandler(TradeOrderRecordDto record) : HttpMessageHandler
    {
        /// <summary>只返回指定记录，其他标识返回未找到。</summary>
        /// <param name="request">详情查询请求。</param>
        /// <param name="cancellationToken">取消请求的标记。</param>
        /// <returns>序列化记录或未找到响应。</returns>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            HttpResponseMessage response = request.RequestUri!.AbsolutePath == "/api/trade-orders/42"
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(record) }
                : new HttpResponseMessage(HttpStatusCode.NotFound);
            return Task.FromResult(response);
        }
    }
}
