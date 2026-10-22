using System;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using SupportResistance.Core;

namespace SupportResistance.Service;

/// <summary>
/// 注册支撑阻力分析服务的 HTTP 路由。
/// </summary>
public static class ApiEndpoints
{
    /// <summary>
    /// 将健康检查、参数和分析接口映射到应用。
    /// </summary>
    /// <param name="app">ASP.NET Core 应用。</param>
    /// <returns>原应用实例，便于链式配置。</returns>
    public static WebApplication MapSupportResistanceEndpoints(this WebApplication app)
    {
        app.MapGet("/", () => Results.Ok(new ServiceInfoResponse
        {
            Endpoints = new[]
            {
                "GET /health",
                "GET /api/v1/parameters/defaults",
                "POST /api/v1/analyze"
            },
            DeploymentNote = "本服务运行纯离线区域分析；实盘交易由 cTrader 中的 SupportResistancePendingBot 执行。"
        }));

        app.MapGet("/health", () => Results.Ok(new HealthResponse
        {
            Status = "ok",
            Version = "1.0.0",
            UtcTime = DateTime.UtcNow
        }));

        app.MapGet("/api/v1/parameters/defaults", () => Results.Ok(new AnalysisParameters()));

        app.MapPost("/api/v1/analyze", (AnalyzeHttpRequest httpRequest) =>
        {
            if (!TryCreateRequest(httpRequest, out AnalysisRequest? analysisRequest, out LinearInstrumentValuation? valuation, out string error))
            {
                return Results.BadRequest(new
                {
                    reasonCode = ReasonCodes.DataUnavailable,
                    message = error
                });
            }

            try
            {
                AnalysisResult result = SupportResistanceAnalyzer.Analyze(analysisRequest, valuation);
                return Results.Ok(result);
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
            {
                return Results.BadRequest(new
                {
                    reasonCode = ReasonCodes.DataUnavailable,
                    message = exception.Message
                });
            }
        });

        return app;
    }

    /// <summary>
    /// 将 HTTP DTO 校验并映射为纯分析请求。
    /// </summary>
    /// <param name="httpRequest">HTTP 请求。</param>
    /// <param name="analysisRequest">成功时输出核心分析请求。</param>
    /// <param name="valuation">成功时输出线性估值。</param>
    /// <param name="error">失败时输出说明。</param>
    /// <returns>请求结构有效时返回 true。</returns>
    private static bool TryCreateRequest(
        AnalyzeHttpRequest? httpRequest,
        out AnalysisRequest analysisRequest,
        out LinearInstrumentValuation valuation,
        out string error)
    {
        analysisRequest = new AnalysisRequest();
        valuation = new LinearInstrumentValuation(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        if (httpRequest is null)
        {
            error = "请求体为空。";
            return false;
        }

        if (string.IsNullOrWhiteSpace(httpRequest.Symbol))
        {
            error = "Symbol 不能为空。";
            return false;
        }

        if (httpRequest.H1Bars is null || httpRequest.H1Bars.Count == 0)
        {
            error = "H1Bars 不能为空。";
            return false;
        }

        if (httpRequest.EntryBars is null || httpRequest.EntryBars.Count == 0)
        {
            error = "EntryBars 不能为空。";
            return false;
        }

        if (httpRequest.SrTimeframeMinutes <= 0
            || httpRequest.EntryTimeframeMinutes <= 0
            || httpRequest.SrTimeframeMinutes < httpRequest.EntryTimeframeMinutes
            || httpRequest.SrTimeframeMinutes % httpRequest.EntryTimeframeMinutes != 0)
        {
            error = "SRTimeframeMinutes 必须是 EntryTimeframeMinutes 的正整数倍。";
            return false;
        }

        InstrumentOptions instrument = httpRequest.Instrument ?? new InstrumentOptions();
        if (!ArePositiveFinite(
                instrument.TickSize,
                instrument.PipSize,
                instrument.VolumeInUnitsMin,
                instrument.VolumeInUnitsMax,
                instrument.VolumeInUnitsStep,
                instrument.VolumeInUnitsPerLot,
                instrument.AccountValuePerPriceUnitPerLot))
        {
            error = "Instrument 的价格、数量或每手价值规格必须为正有限值。";
            return false;
        }

        if (instrument.VolumeInUnitsMax < instrument.VolumeInUnitsMin)
        {
            error = "VolumeInUnitsMax 不能小于 VolumeInUnitsMin。";
            return false;
        }

        if (!MarketMath.IsFinite(instrument.CommissionPerLot)
            || !MarketMath.IsFinite(instrument.SwapPerLot)
            || !MarketMath.IsFinite(instrument.AccountBalance)
            || !MarketMath.IsFinite(instrument.AccountEquity)
            || !MarketMath.IsFinite(instrument.FreeMargin)
            || !MarketMath.IsFinite(instrument.EstimatedMarginPerUnit))
        {
            error = "Instrument 的金额字段必须为有限值。";
            return false;
        }

        valuation = new LinearInstrumentValuation(
            instrument.TickSize,
            instrument.PipSize,
            instrument.VolumeInUnitsMin,
            instrument.VolumeInUnitsMax,
            instrument.VolumeInUnitsStep,
            instrument.VolumeInUnitsPerLot,
            instrument.AccountValuePerPriceUnitPerLot,
            instrument.CommissionPerLot,
            instrument.SwapPerLot,
            instrument.AccountBalance,
            instrument.AccountEquity,
            instrument.FreeMargin,
            instrument.EstimatedMarginPerUnit);
        analysisRequest = new AnalysisRequest
        {
            Symbol = httpRequest.Symbol.Trim(),
            CutoffUtc = MarketMath.AsUtc(httpRequest.CutoffUtc),
            H1Bars = httpRequest.H1Bars,
            EntryBars = httpRequest.EntryBars,
            Bid = httpRequest.Bid,
            Ask = httpRequest.Ask,
            QuoteTimeUtc = MarketMath.AsUtc(httpRequest.QuoteTimeUtc),
            SrTimeframeMinutes = httpRequest.SrTimeframeMinutes,
            EntryTimeframeMinutes = httpRequest.EntryTimeframeMinutes,
            ConsumedZoneIds = httpRequest.ConsumedZoneIds is null ? Array.Empty<string>() : httpRequest.ConsumedZoneIds,
            Parameters = httpRequest.Parameters ?? new AnalysisParameters()
        };
        error = string.Empty;
        return true;
    }

    /// <summary>
    /// 判断全部输入均为正有限值。
    /// </summary>
    /// <param name="values">待检查值。</param>
    /// <returns>全部值大于 0 且有限时返回 true。</returns>
    private static bool ArePositiveFinite(params double[] values)
    {
        return values.All(value => MarketMath.IsFinite(value) && value > 0);
    }
}
