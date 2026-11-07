// 开仓页行情图表：用 Lightweight Charts 绘制当前用户 MT5 的真实 K 线，
// 品种跟随开仓表单的选择，周期可切换，最新 K 线经 WebSocket 收到应答后立即续发请求、不断循环刷新；
// 向左拖动接近已加载范围左边缘时，自动向前补载更早一批历史 K 线。
// 工具栏「十字光标」开启后，触摸拖动不再平移图表，改为十字光标实时跟随手指（或鼠标）移动，方便在手机上读价。
// 工具栏「指标」可在图上实时开关本地计算的 SMA、布林带、RSI 与 MACD（选择记在浏览器里）；
// 工具栏「画线」提供趋势线与水平线两种基础画线，按品种和周期保存在浏览器里。
(() => {
    "use strict";

    const container = document.getElementById("mt5Chart");
    const statusEl = document.getElementById("chartStatus");
    const symbolSelect = document.getElementById("Symbol");
    if (!container) {
        return;
    }

    function setStatus(text) {
        if (statusEl) {
            statusEl.textContent = text;
        }
    }

    if (!window.LightweightCharts || !window.OpenOrdersChartMath) {
        setStatus("图表库加载失败，请刷新页面重试。");
        return;
    }

    const math = window.OpenOrdersChartMath;
    const upColor = "#26a69a";
    const downColor = "#ef5350";

    // 当前开启的指标集合（sma / bollinger / rsi / macd），由工具栏「指标」菜单实时开关，
    // 选择保存在浏览器本地存储里，下次打开页面保持。
    const studyStorageKey = "openorders.chartStudies";
    const knownStudies = [
        "sma", "ema", "vwap", "bollinger", "donchian", "sar", "supertrend",
        "wma", "dema", "tema", "hma", "ichimoku", "keltner", "envelopes", "pivots", "zigzag", "srlevels",
        "signals", "patterns",
        "rsi", "macd", "stochastic", "cci", "atr", "adx", "williams", "obv", "roc",
        "mfi", "momentum", "ao", "trix", "dpo", "ultimate", "cmf", "chaikin", "force", "ppo",
        "stochrsi", "coppock", "aroon", "adl", "vortex"
    ];
    const activeStudies = new Set();
    try {
        const savedStudies = JSON.parse(window.localStorage.getItem(studyStorageKey) ?? "[]");
        if (Array.isArray(savedStudies)) {
            savedStudies.forEach((item) => {
                if (knownStudies.includes(item)) {
                    activeStudies.add(item);
                }
            });
        }
    } catch {
        // 本地存储不可用时默认不开指标，仅本次会话内可切换。
    }

    // ===== 指标参数：每个可调指标登记参数定义，用户修改的值存 localStorage 并覆盖默认 =====
    const studyParamsStorageKey = "openorders.chartStudyParams";
    const STUDY_PARAM_DEFS = {
        sma: [{ name: "period", label: "周期", def: 20, min: 2, max: 500 }],
        ema: [{ name: "period", label: "周期", def: 20, min: 2, max: 500 }],
        bollinger: [
            { name: "period", label: "周期", def: 20, min: 2, max: 200 },
            { name: "mult", label: "倍数", def: 2, min: 0.5, max: 5, step: 0.1 }
        ],
        donchian: [{ name: "period", label: "周期", def: 20, min: 2, max: 200 }],
        sar: [
            { name: "step", label: "步长", def: 0.02, min: 0.001, max: 0.1, step: 0.001 },
            { name: "maxStep", label: "最大步长", def: 0.2, min: 0.01, max: 1, step: 0.01 }
        ],
        supertrend: [
            { name: "period", label: "ATR周期", def: 10, min: 2, max: 100 },
            { name: "mult", label: "倍数", def: 3, min: 0.5, max: 10, step: 0.5 }
        ],
        wma: [{ name: "period", label: "周期", def: 20, min: 2, max: 500 }],
        dema: [{ name: "period", label: "周期", def: 20, min: 2, max: 500 }],
        tema: [{ name: "period", label: "周期", def: 20, min: 2, max: 500 }],
        hma: [{ name: "period", label: "周期", def: 20, min: 2, max: 500 }],
        ichimoku: [
            { name: "tenkan", label: "转换线", def: 9, min: 1, max: 100 },
            { name: "kijun", label: "基准线", def: 26, min: 1, max: 200 },
            { name: "senkouB", label: "先行带B", def: 52, min: 1, max: 300 },
            { name: "displacement", label: "位移", def: 26, min: 0, max: 100 }
        ],
        keltner: [
            { name: "emaPeriod", label: "EMA周期", def: 20, min: 2, max: 200 },
            { name: "atrPeriod", label: "ATR周期", def: 10, min: 2, max: 100 },
            { name: "mult", label: "倍数", def: 2, min: 0.5, max: 5, step: 0.1 }
        ],
        envelopes: [
            { name: "period", label: "周期", def: 20, min: 2, max: 200 },
            { name: "deviation", label: "偏移%", def: 0.5, min: 0.05, max: 5, step: 0.05 }
        ],
        zigzag: [{ name: "deviation", label: "偏离%", def: 0.5, min: 0.05, max: 10, step: 0.05 }],
        signals: [
            { name: "fast", label: "快线EMA", def: 9, min: 2, max: 200 },
            { name: "slow", label: "慢线EMA", def: 21, min: 3, max: 500 }
        ],
        rsi: [{ name: "period", label: "周期", def: 14, min: 2, max: 100 }],
        macd: [
            { name: "fast", label: "快线", def: 12, min: 2, max: 100 },
            { name: "slow", label: "慢线", def: 26, min: 3, max: 200 },
            { name: "signal", label: "信号线", def: 9, min: 2, max: 100 }
        ],
        stochastic: [
            { name: "kPeriod", label: "%K周期", def: 14, min: 2, max: 100 },
            { name: "dPeriod", label: "%D周期", def: 3, min: 1, max: 50 }
        ],
        cci: [{ name: "period", label: "周期", def: 20, min: 2, max: 200 }],
        atr: [{ name: "period", label: "周期", def: 14, min: 2, max: 100 }],
        adx: [{ name: "period", label: "周期", def: 14, min: 2, max: 100 }],
        williams: [{ name: "period", label: "周期", def: 14, min: 2, max: 100 }],
        roc: [{ name: "period", label: "周期", def: 12, min: 1, max: 200 }],
        mfi: [{ name: "period", label: "周期", def: 14, min: 2, max: 100 }],
        momentum: [{ name: "period", label: "周期", def: 10, min: 1, max: 200 }],
        ao: [
            { name: "fast", label: "快周期", def: 5, min: 1, max: 100 },
            { name: "slow", label: "慢周期", def: 34, min: 2, max: 200 }
        ],
        trix: [{ name: "period", label: "周期", def: 15, min: 2, max: 100 }],
        dpo: [{ name: "period", label: "周期", def: 20, min: 2, max: 200 }],
        ultimate: [
            { name: "fast", label: "快周期", def: 7, min: 1, max: 100 },
            { name: "mid", label: "中周期", def: 14, min: 2, max: 100 },
            { name: "slow", label: "慢周期", def: 28, min: 3, max: 200 }
        ],
        cmf: [{ name: "period", label: "周期", def: 20, min: 2, max: 200 }],
        chaikin: [
            { name: "fast", label: "快周期", def: 3, min: 1, max: 100 },
            { name: "slow", label: "慢周期", def: 10, min: 2, max: 100 }
        ],
        force: [{ name: "period", label: "周期", def: 13, min: 1, max: 100 }],
        ppo: [
            { name: "fast", label: "快线", def: 12, min: 2, max: 100 },
            { name: "slow", label: "慢线", def: 26, min: 3, max: 200 },
            { name: "signal", label: "信号线", def: 9, min: 2, max: 100 }
        ],
        stochrsi: [
            { name: "rsiPeriod", label: "RSI周期", def: 14, min: 2, max: 100 },
            { name: "stochPeriod", label: "随机周期", def: 14, min: 2, max: 100 },
            { name: "smoothK", label: "%K平滑", def: 3, min: 1, max: 50 },
            { name: "smoothD", label: "%D平滑", def: 3, min: 1, max: 50 }
        ],
        coppock: [
            { name: "longPeriod", label: "长ROC", def: 14, min: 2, max: 100 },
            { name: "shortPeriod", label: "短ROC", def: 11, min: 2, max: 100 },
            { name: "wmaPeriod", label: "WMA周期", def: 10, min: 1, max: 100 }
        ],
        aroon: [{ name: "period", label: "周期", def: 25, min: 2, max: 200 }],
        vortex: [{ name: "period", label: "周期", def: 14, min: 2, max: 100 }]
    };

    let savedStudyParams = {};
    try {
        const parsedParams = JSON.parse(window.localStorage.getItem(studyParamsStorageKey) ?? "{}");
        if (parsedParams && typeof parsedParams === "object") {
            savedStudyParams = parsedParams;
        }
    } catch {
        savedStudyParams = {};
    }

    const resolvedStudyParams = {};

    function rebuildStudyParams() {
        Object.keys(resolvedStudyParams).forEach((key) => delete resolvedStudyParams[key]);
        Object.entries(STUDY_PARAM_DEFS).forEach(([key, defs]) => {
            const resolved = {};
            defs.forEach((param) => {
                const saved = savedStudyParams[key]?.[param.name];
                resolved[param.name] = typeof saved === "number" && Number.isFinite(saved) ? saved : param.def;
            });
            resolvedStudyParams[key] = resolved;
        });
    }

    rebuildStudyParams();

    // 取某个指标的生效参数（注册表的 compute 里调用）。
    function sp(key) {
        return resolvedStudyParams[key] || {};
    }

    function persistStudyParams() {
        try {
            window.localStorage.setItem(studyParamsStorageKey, JSON.stringify(savedStudyParams));
        } catch {
            // 本地存储不可用时仅本次会话内生效。
        }
    }

    const chart = LightweightCharts.createChart(container, {
        autoSize: true,
        layout: {
            background: { type: "solid", color: "#0f0f0f" },
            textColor: "#d1d4dc",
            fontSize: 12,
            attributionLogo: false
        },
        grid: {
            vertLines: { color: "rgba(242, 242, 242, 0.08)" },
            horzLines: { color: "rgba(242, 242, 242, 0.08)" }
        },
        rightPriceScale: { borderColor: "#343a40" },
        timeScale: { borderColor: "#343a40", timeVisible: true, secondsVisible: false },
        // 十字光标用 Normal 模式：交点精确落在指针位置并实时跟随，不吸附到最近的 K 线。
        crosshair: { mode: LightweightCharts.CrosshairMode.Normal }
    });

    const candleSeries = chart.addSeries(LightweightCharts.CandlestickSeries, {
        upColor,
        downColor,
        borderVisible: false,
        wickUpColor: upColor,
        wickDownColor: downColor
    }, 0);
    chart.priceScale("right").applyOptions({ scaleMargins: { top: 0.06, bottom: 0.18 } });

    const volumeSeries = chart.addSeries(LightweightCharts.HistogramSeries, {
        priceFormat: { type: "volume" },
        priceScaleId: ""
    }, 0);
    chart.priceScale("").applyOptions({ scaleMargins: { top: 0.84, bottom: 0 } });

    const lineOptions = {
        lineWidth: 1,
        priceLineVisible: false,
        lastValueVisible: false,
        crosshairMarkerVisible: false
    };

    // 指标注册表：主图指标在主窗格叠加；副图指标按 PANE_STUDY_ORDER 顺序各占一个窗格。
    // 每个指标登记：compute 用数学模块算出「线名 -> 数据」；lines 描述每条线的类型与样式；
    // attach 可在序列建好后补充参考价线（如 RSI 的 70/30）。
    function studyLine(color, extra) {
        return { kind: "line", options: { ...lineOptions, color, ...(extra || {}) } };
    }

    function bandLine(price, color, title) {
        return { price, color, lineWidth: 1, lineStyle: 2, axisLabelVisible: true, title };
    }

    const MAIN_STUDIES = {
        sma: { compute: (bars) => ({ main: math.smaSeries(bars, sp("sma").period) }), lines: { main: studyLine("#f7b924") } },
        ema: { compute: (bars) => ({ main: math.emaSeries(bars, sp("ema").period) }), lines: { main: studyLine("#42a5f5") } },
        vwap: { compute: (bars) => ({ main: math.vwapSeries(bars) }), lines: { main: studyLine("#ab47bc") } },
        bollinger: {
            compute: (bars) => math.bollingerSeries(bars, sp("bollinger").period, sp("bollinger").mult),
            lines: {
                upper: studyLine("rgba(110, 168, 254, 0.7)"),
                middle: studyLine("rgba(110, 168, 254, 0.95)"),
                lower: studyLine("rgba(110, 168, 254, 0.7)")
            }
        },
        donchian: {
            compute: (bars) => math.donchianSeries(bars, sp("donchian").period),
            lines: {
                upper: studyLine("rgba(38, 166, 154, 0.8)"),
                middle: studyLine("rgba(120, 123, 134, 0.8)"),
                lower: studyLine("rgba(239, 83, 80, 0.8)")
            }
        },
        sar: {
            compute: (bars) => ({ main: math.sarSeries(bars, sp("sar").step, sp("sar").maxStep) }),
            lines: { main: { kind: "line", options: { ...lineOptions, color: "#e91e63", lineVisible: false, pointMarkersVisible: true, pointMarkersRadius: 2 } } }
        },
        supertrend: { compute: (bars) => ({ main: math.supertrendSeries(bars, sp("supertrend").period, sp("supertrend").mult) }), lines: { main: studyLine("#089981") } },
        wma: { compute: (bars) => ({ main: math.wmaSeries(bars, sp("wma").period) }), lines: { main: studyLine("#ff7043") } },
        dema: { compute: (bars) => ({ main: math.demaSeries(bars, sp("dema").period) }), lines: { main: studyLine("#26c6da") } },
        tema: { compute: (bars) => ({ main: math.temaSeries(bars, sp("tema").period) }), lines: { main: studyLine("#9ccc65") } },
        hma: { compute: (bars) => ({ main: math.hmaSeries(bars, sp("hma").period) }), lines: { main: studyLine("#ec407a") } },
        ichimoku: {
            compute: (bars) => math.ichimokuSeries(bars, sp("ichimoku").tenkan, sp("ichimoku").kijun, sp("ichimoku").senkouB, sp("ichimoku").displacement),
            lines: {
                tenkan: studyLine("#0496ff"),
                kijun: studyLine("#991515"),
                senkouA: studyLine("rgba(67, 160, 71, 0.8)"),
                senkouB: studyLine("rgba(239, 83, 80, 0.8)"),
                chikou: studyLine("rgba(120, 123, 134, 0.9)")
            }
        },
        keltner: {
            compute: (bars) => math.keltnerSeries(bars, sp("keltner").emaPeriod, sp("keltner").atrPeriod, sp("keltner").mult),
            lines: {
                upper: studyLine("rgba(171, 71, 188, 0.7)"),
                middle: studyLine("rgba(171, 71, 188, 0.95)"),
                lower: studyLine("rgba(171, 71, 188, 0.7)")
            }
        },
        envelopes: {
            compute: (bars) => math.envelopesSeries(bars, sp("envelopes").period, sp("envelopes").deviation),
            lines: {
                upper: studyLine("rgba(255, 167, 38, 0.7)"),
                middle: studyLine("rgba(255, 167, 38, 0.95)"),
                lower: studyLine("rgba(255, 167, 38, 0.7)")
            }
        },
        pivots: {
            compute: (bars) => math.pivotSeries(bars),
            lines: {
                p: studyLine("rgba(209, 212, 220, 0.95)"),
                r1: studyLine("rgba(239, 83, 80, 0.75)"),
                s1: studyLine("rgba(38, 166, 154, 0.75)"),
                r2: studyLine("rgba(239, 83, 80, 0.55)"),
                s2: studyLine("rgba(38, 166, 154, 0.55)"),
                r3: studyLine("rgba(239, 83, 80, 0.4)"),
                s3: studyLine("rgba(38, 166, 154, 0.4)")
            }
        },
        zigzag: { compute: (bars) => ({ main: math.zigzagSeries(bars, sp("zigzag").deviation) }), lines: { main: studyLine("#fdd835") } }
    };

    const PANE_STUDY_ORDER = [
        "rsi", "macd", "stochastic", "cci", "atr", "adx", "williams", "obv", "roc",
        "mfi", "momentum", "ao", "trix", "dpo", "ultimate", "cmf", "chaikin", "force", "ppo",
        "stochrsi", "coppock", "aroon", "adl", "vortex"
    ];

    const PANE_STUDIES = {
        rsi: {
            compute: (bars) => ({ main: math.rsiSeries(bars, sp("rsi").period) }),
            lines: { main: studyLine("#b39ddb", { lastValueVisible: true }) },
            attach: (set) => {
                set.main.createPriceLine(bandLine(70, "rgba(239, 83, 80, 0.6)", "70"));
                set.main.createPriceLine(bandLine(30, "rgba(38, 166, 154, 0.6)", "30"));
            }
        },
        macd: {
            compute: (bars) => {
                const result = math.macdSeries(bars, sp("macd").fast, sp("macd").slow, sp("macd").signal);
                return {
                    macd: result.macd,
                    signal: result.signal,
                    histogram: result.histogram.map((point) => ({
                        ...point,
                        color: point.value >= 0 ? "rgba(38, 166, 154, 0.5)" : "rgba(239, 83, 80, 0.5)"
                    }))
                };
            },
            lines: {
                histogram: { kind: "histogram", options: { priceLineVisible: false, lastValueVisible: false } },
                macd: studyLine("#6ea8fe"),
                signal: studyLine("#f7b924")
            }
        },
        stochastic: {
            compute: (bars) => math.stochasticSeries(bars, sp("stochastic").kPeriod, sp("stochastic").dPeriod),
            lines: { k: studyLine("#6ea8fe", { lastValueVisible: true }), d: studyLine("#f7b924", { lastValueVisible: true }) },
            attach: (set) => {
                set.k.createPriceLine(bandLine(80, "rgba(239, 83, 80, 0.6)", "80"));
                set.k.createPriceLine(bandLine(20, "rgba(38, 166, 154, 0.6)", "20"));
            }
        },
        cci: { compute: (bars) => ({ main: math.cciSeries(bars, sp("cci").period) }), lines: { main: studyLine("#4dd0e1", { lastValueVisible: true }) } },
        atr: { compute: (bars) => ({ main: math.atrSeries(bars, sp("atr").period) }), lines: { main: studyLine("#ffb74d", { lastValueVisible: true }) } },
        adx: {
            compute: (bars) => math.adxSeries(bars, sp("adx").period),
            lines: {
                adx: studyLine("#ffffff", { lastValueVisible: true }),
                plusDi: studyLine("#26a69a"),
                minusDi: studyLine("#ef5350")
            }
        },
        williams: {
            compute: (bars) => ({ main: math.williamsRSeries(bars, sp("williams").period) }),
            lines: { main: studyLine("#ba68c8", { lastValueVisible: true }) },
            attach: (set) => {
                set.main.createPriceLine(bandLine(-20, "rgba(239, 83, 80, 0.6)", "-20"));
                set.main.createPriceLine(bandLine(-80, "rgba(38, 166, 154, 0.6)", "-80"));
            }
        },
        obv: { compute: (bars) => ({ main: math.obvSeries(bars) }), lines: { main: studyLine("#81c784", { lastValueVisible: true }) } },
        roc: { compute: (bars) => ({ main: math.rocSeries(bars, sp("roc").period) }), lines: { main: studyLine("#ffd54f", { lastValueVisible: true }) } },
        mfi: {
            compute: (bars) => ({ main: math.mfiSeries(bars, sp("mfi").period) }),
            lines: { main: studyLine("#4fc3f7", { lastValueVisible: true }) },
            attach: (set) => {
                set.main.createPriceLine(bandLine(80, "rgba(239, 83, 80, 0.6)", "80"));
                set.main.createPriceLine(bandLine(20, "rgba(38, 166, 154, 0.6)", "20"));
            }
        },
        momentum: { compute: (bars) => ({ main: math.momentumSeries(bars, sp("momentum").period) }), lines: { main: studyLine("#a1887f", { lastValueVisible: true }) } },
        ao: {
            compute: (bars) => ({
                histogram: math.aoSeries(bars, sp("ao").fast, sp("ao").slow).map((point) => ({
                    ...point,
                    color: point.value >= 0 ? "rgba(38, 166, 154, 0.5)" : "rgba(239, 83, 80, 0.5)"
                }))
            }),
            lines: {
                histogram: { kind: "histogram", options: { priceLineVisible: false, lastValueVisible: true } }
            }
        },
        trix: { compute: (bars) => ({ main: math.trixSeries(bars, sp("trix").period) }), lines: { main: studyLine("#7986cb", { lastValueVisible: true }) } },
        dpo: { compute: (bars) => ({ main: math.dpoSeries(bars, sp("dpo").period) }), lines: { main: studyLine("#64b5f6", { lastValueVisible: true }) } },
        ultimate: {
            compute: (bars) => ({ main: math.ultimateOscillatorSeries(bars, sp("ultimate").fast, sp("ultimate").mid, sp("ultimate").slow) }),
            lines: { main: studyLine("#ba68c8", { lastValueVisible: true }) },
            attach: (set) => {
                set.main.createPriceLine(bandLine(70, "rgba(239, 83, 80, 0.6)", "70"));
                set.main.createPriceLine(bandLine(30, "rgba(38, 166, 154, 0.6)", "30"));
            }
        },
        cmf: { compute: (bars) => ({ main: math.cmfSeries(bars, sp("cmf").period) }), lines: { main: studyLine("#4db6ac", { lastValueVisible: true }) } },
        chaikin: { compute: (bars) => ({ main: math.chaikinOscSeries(bars, sp("chaikin").fast, sp("chaikin").slow) }), lines: { main: studyLine("#e57373", { lastValueVisible: true }) } },
        force: { compute: (bars) => ({ main: math.forceIndexSeries(bars, sp("force").period) }), lines: { main: studyLine("#dce775", { lastValueVisible: true }) } },
        ppo: {
            compute: (bars) => {
                const result = math.ppoSeries(bars, sp("ppo").fast, sp("ppo").slow, sp("ppo").signal);
                return {
                    ppo: result.ppo,
                    signal: result.signal,
                    histogram: result.histogram.map((point) => ({
                        ...point,
                        color: point.value >= 0 ? "rgba(38, 166, 154, 0.5)" : "rgba(239, 83, 80, 0.5)"
                    }))
                };
            },
            lines: {
                histogram: { kind: "histogram", options: { priceLineVisible: false, lastValueVisible: false } },
                ppo: studyLine("#6ea8fe"),
                signal: studyLine("#f7b924")
            }
        },
        stochrsi: {
            compute: (bars) => math.stochRsiSeries(bars, sp("stochrsi").rsiPeriod, sp("stochrsi").stochPeriod, sp("stochrsi").smoothK, sp("stochrsi").smoothD),
            lines: { k: studyLine("#6ea8fe", { lastValueVisible: true }), d: studyLine("#f7b924", { lastValueVisible: true }) },
            attach: (set) => {
                set.k.createPriceLine(bandLine(80, "rgba(239, 83, 80, 0.6)", "80"));
                set.k.createPriceLine(bandLine(20, "rgba(38, 166, 154, 0.6)", "20"));
            }
        },
        coppock: { compute: (bars) => ({ main: math.coppockSeries(bars, sp("coppock").longPeriod, sp("coppock").shortPeriod, sp("coppock").wmaPeriod) }), lines: { main: studyLine("#ffb74d", { lastValueVisible: true }) } },
        aroon: {
            compute: (bars) => math.aroonSeries(bars, sp("aroon").period),
            lines: {
                up: studyLine("#26a69a", { lastValueVisible: true }),
                down: studyLine("#ef5350", { lastValueVisible: true })
            }
        },
        adl: { compute: (bars) => ({ main: math.adlSeries(bars) }), lines: { main: studyLine("#90a4ae", { lastValueVisible: true }) } },
        vortex: {
            compute: (bars) => math.vortexSeries(bars, sp("vortex").period),
            lines: {
                plus: studyLine("#26a69a", { lastValueVisible: true }),
                minus: studyLine("#ef5350", { lastValueVisible: true })
            }
        }
    };

    // 当前已创建序列的指标集合：指标名 -> { 线名 -> 序列 }；副图窗格序号另行记录。
    const studySets = new Map();
    const paneStudyIndexes = new Map();

    // 自动支撑/阻力（srlevels）不是线序列，而是挂在 K 线序列上的价格线，
    // 每次整表应用时按最新拐点聚类结果整体重建（关闭指标或数据为空时清空）。
    const levelPriceLines = [];

    function syncLevelLines() {
        while (levelPriceLines.length > 0) {
            candleSeries.removePriceLine(levelPriceLines.pop());
        }

        if (!activeStudies.has("srlevels") || state.bars.length === 0) {
            return;
        }

        math.autoLevels(state.bars).forEach((level) => {
            levelPriceLines.push(candleSeries.createPriceLine({
                price: level.price,
                color: level.kind === "resistance" ? "rgba(239, 83, 80, 0.8)" : "rgba(38, 166, 154, 0.8)",
                lineWidth: 1,
                lineStyle: 2,
                axisLabelVisible: true,
                title: `${level.kind === "resistance" ? "阻力" : "支撑"}×${level.touches}`
            }));
        });
    }

    // 信号标记（signals = EMA 金叉/死叉；patterns = K 线强形态，只标最近 80 根）：
    // 用图表库的标记插件挂在 K 线序列上，数据应用后整体重设。
    let markersPlugin = null;

    function syncSignalMarkers() {
        const markers = [];
        if (state.bars.length > 0 && activeStudies.has("signals")) {
            const params = sp("signals");
            math.emaCrossSignals(state.bars, params.fast, params.slow).forEach((signal) => {
                markers.push(signal.kind === "golden"
                    ? { time: signal.time, position: "belowBar", shape: "arrowUp", color: "#26a69a", text: "金叉" }
                    : { time: signal.time, position: "aboveBar", shape: "arrowDown", color: "#ef5350", text: "死叉" });
            });
        }

        if (state.bars.length > 0 && activeStudies.has("patterns")) {
            math.patternSignals(state.bars.slice(-80)).forEach((pattern) => {
                markers.push(pattern.direction === "bullish"
                    ? { time: pattern.time, position: "belowBar", shape: "circle", color: "#089981", text: pattern.name }
                    : { time: pattern.time, position: "aboveBar", shape: "circle", color: "#f23645", text: pattern.name });
            });
        }

        markers.sort((a, b) => a.time - b.time);
        if (!markersPlugin) {
            markersPlugin = LightweightCharts.createSeriesMarkers(candleSeries, markers);
        } else {
            markersPlugin.setMarkers(markers);
        }
    }

    // 移除一个指标序列并清掉它的增量应用记录。
    function removeSeriesTracked(series) {
        if (!series) {
            return;
        }

        chart.removeSeries(series);
        lastAppliedTime.delete(series);
    }

    function createStudySet(definition, paneIndex) {
        const set = {};
        Object.entries(definition.lines).forEach(([name, line]) => {
            const seriesType = line.kind === "histogram" ? LightweightCharts.HistogramSeries : LightweightCharts.LineSeries;
            set[name] = chart.addSeries(seriesType, line.options, paneIndex);
        });
        if (definition.attach) {
            definition.attach(set);
        }

        return set;
    }

    function removeStudySet(set) {
        if (!set) {
            return;
        }

        Object.values(set).forEach((series) => removeSeriesTracked(series));
    }

    // 按当前开启集合同步指标序列：主图指标直接增删序列；副图窗格整体拆除后
    // 按固定顺序重建，保证窗格序号稳定、开关任意组合都不会错位。
    function syncStudySeries() {
        Object.keys(MAIN_STUDIES).forEach((key) => {
            if (activeStudies.has(key)) {
                if (!studySets.has(key)) {
                    studySets.set(key, createStudySet(MAIN_STUDIES[key], 0));
                }
            } else if (studySets.has(key)) {
                removeStudySet(studySets.get(key));
                studySets.delete(key);
            }
        });

        PANE_STUDY_ORDER.forEach((key) => {
            if (studySets.has(key)) {
                removeStudySet(studySets.get(key));
                studySets.delete(key);
            }
        });

        [...paneStudyIndexes.values()]
            .filter((paneIndex) => paneIndex > 0)
            .sort((a, b) => b - a)
            .forEach((paneIndex) => chart.removePane(paneIndex));
        paneStudyIndexes.clear();

        PANE_STUDY_ORDER.forEach((key) => {
            if (!activeStudies.has(key)) {
                return;
            }

            chart.addPane();
            const paneIndex = chart.panes().length - 1;
            chart.panes()[paneIndex].setStretchFactor(0.32);
            paneStudyIndexes.set(key, paneIndex);
            studySets.set(key, createStudySet(PANE_STUDIES[key], paneIndex));
        });
    }

    syncStudySeries();

    const state = {
        symbol: "",
        timeframe: "H1",
        bars: [],
        // 聚合周期（W1/MN）下保留的日线源数据；展示 K 线由它聚合而来，非聚合周期为 null。
        sourceBars: null,
        loading: false,
        generation: 0,
        // 向左翻页补载更早历史的状态：正在补载、已确认没有更早数据、上次整表加载完成时间。
        loadingHistory: false,
        historyExhausted: false,
        lastFullLoadAt: 0,
        // 尾根增量刷新正在进行（与整表加载的 loading 分开，避免两者互相误挡）。
        tailRunning: false
    };

    // 记录每个线序列已应用的最后时间，增量 update 时只补该时间之后的点，
    // 避免向 Lightweight Charts 传入早于现有数据的时间而报错。
    const lastAppliedTime = new Map();

    // 周线/月线没有直供数据：向 EA/MCP 取日线后在前端聚合（见 math.aggregateBars）。
    function isAggregated() {
        return state.timeframe === "W1" || state.timeframe === "MN";
    }

    function effectiveTimeframe() {
        return isAggregated() ? "D1" : state.timeframe;
    }

    // 把一批源 K 线装入状态：聚合周期下先存日线再聚合出展示 K 线。
    function ingestBars(rawBars) {
        if (isAggregated()) {
            state.sourceBars = rawBars;
            state.bars = math.aggregateBars(rawBars, state.timeframe);
        } else {
            state.sourceBars = null;
            state.bars = rawBars;
        }
    }

    // 画线层（脚本后段）初始化完成后置真；品种切换在画线层就绪前只加载数据、不碰画线集。
    let drawingsReady = false;

    function volumePoint(bar) {
        return {
            time: bar.time,
            value: bar.volume,
            color: bar.close >= bar.open ? "rgba(38, 166, 154, 0.5)" : "rgba(239, 83, 80, 0.5)"
        };
    }

    function hasVolume() {
        return state.bars.some((bar) => bar.volume > 0);
    }

    // 计算某个指标在当前 K 线上的全部线数据。
    function computeStudyData(key) {
        const definition = MAIN_STUDIES[key] || PANE_STUDIES[key];
        return definition ? definition.compute(state.bars) : null;
    }


    function setLineData(series, data) {
        if (!series || !data) {
            return;
        }

        series.setData(data);
        lastAppliedTime.set(series, data.length > 0 ? data[data.length - 1].time : 0);
    }

    function updateLineData(series, data, fromTime) {
        if (!series || !data) {
            return;
        }

        const lastTime = lastAppliedTime.get(series) ?? 0;
        data.forEach((point) => {
            if (point.time >= fromTime && point.time >= lastTime) {
                series.update(point);
                lastAppliedTime.set(series, point.time);
            }
        });
    }

    function applyAllSeries() {
        const bars = state.bars;
        const shown = displayBars();
        candleSeries.setData(shown);
        volumeSeries.setData(hasVolume() ? bars.map(volumePoint) : []);
        if (altSeries) {
            setLineData(altSeries, closeData());
        }

        if (barSeries) {
            setLineData(barSeries, bars);
        }

        updateLegend(shown[shown.length - 1]);
        studySets.forEach((set, key) => {
            const data = computeStudyData(key);
            if (!data) {
                return;
            }

            Object.entries(set).forEach(([name, series]) => setLineData(series, data[name]));
        });

        syncLevelLines();
        syncSignalMarkers();
        syncAlertLines();
        redrawDrawings();
    }


    function applyFull() {
        applyAllSeries();
        chart.timeScale().fitContent();
    }

    function applyIncremental(changedBars, fromTime) {
        if (chartType === "heikin") {
            // 平均 K 线每根都依赖前一根的平滑值，增量更新改为整表重算。
            applyAllSeries();
            return;
        }

        changedBars.forEach((bar) => {
            candleSeries.update(bar);
            if (barSeries) {
                barSeries.update(bar);
            }

            if (hasVolume()) {
                volumeSeries.update(volumePoint(bar));
            }
        });

        studySets.forEach((set, key) => {
            const data = computeStudyData(key);
            if (!data) {
                return;
            }

            Object.entries(set).forEach(([name, series]) => updateLineData(series, data[name], fromTime));
        });

        if (altSeries) {
            updateLineData(altSeries, closeData(), fromTime);
        }

        updateLegend(state.bars[state.bars.length - 1]);
        syncLevelLines();
        syncSignalMarkers();
        redrawDrawings();
    }


    async function fetchBarsHttp(count, before = null) {
        let url = `/api/market/chart-history?symbol=${encodeURIComponent(state.symbol)}&timeframe=${encodeURIComponent(effectiveTimeframe())}&count=${count}`;
        if (before) {
            url += `&before=${before}`;
        }
        const response = await fetch(url, {
            cache: "no-store",
            credentials: "same-origin",
            headers: { Accept: "application/json" }
        });
        if (response.status === 401) {
            const returnUrl = `${window.location.pathname}${window.location.search}`;
            window.location.assign(`/Account/Login?ReturnUrl=${encodeURIComponent(returnUrl)}`);
            throw new Error("登录已过期，正在跳转到登录页。");
        }

        const payload = await response.json().catch(() => null);
        if (!response.ok) {
            throw new Error(payload?.error || `读取失败（HTTP ${response.status}）`);
        }

        return Array.isArray(payload) ? payload : [];
    }

    // K 线主通道：浏览器连站点的 /eawebsocket 中转端点，把 EA 的成帧协议直发给 EA
    // （站点经它与 EA 的唯一连接转发），应答按请求编号回帧。通道不可用时退回 HTTP 接口。
    const chartChannel = {
        socket: null,
        connecting: null,
        pending: null,
        sequence: 0
    };

    function chartSocketUrl() {
        const scheme = window.location.protocol === "https:" ? "wss:" : "ws:";
        return `${scheme}//${window.location.host}/eawebsocket`;
    }

    function rejectChartPending(error) {
        if (!chartChannel.pending) {
            return;
        }

        const pending = chartChannel.pending;
        chartChannel.pending = null;
        window.clearTimeout(pending.timer);
        pending.reject(error);
    }

    function ensureChartSocket() {
        if (chartChannel.socket && chartChannel.socket.readyState === WebSocket.OPEN) {
            return Promise.resolve(chartChannel.socket);
        }

        if (chartChannel.connecting) {
            return chartChannel.connecting;
        }

        chartChannel.connecting = new Promise((resolve, reject) => {
            let socket;
            try {
                socket = new WebSocket(chartSocketUrl());
            } catch (error) {
                chartChannel.connecting = null;
                reject(error);
                return;
            }

            chartChannel.socket = socket;
            socket.addEventListener("open", () => {
                chartChannel.connecting = null;
                resolve(socket);
            });
            socket.addEventListener("message", (event) => {
                const text = typeof event.data === "string" ? event.data : "";
                const newline = text.indexOf("\n");
                if (newline <= 0 || !chartChannel.pending) {
                    return;
                }

                const id = text.slice(0, newline);
                if (id !== chartChannel.pending.id) {
                    return;
                }

                const pending = chartChannel.pending;
                chartChannel.pending = null;
                window.clearTimeout(pending.timer);
                let payload = null;
                try {
                    payload = JSON.parse(text.slice(newline + 1));
                } catch {
                    payload = null;
                }

                if (Array.isArray(payload)) {
                    pending.resolve(payload);
                } else if (payload && typeof payload.error === "string") {
                    pending.reject(new Error(payload.error));
                } else if (payload && typeof payload.Error === "string") {
                    pending.reject(new Error(`EA 返回错误：${payload.Error}`));
                } else {
                    pending.reject(new Error("EA 返回了无法识别的图表数据。"));
                }
            });
            const onDown = () => {
                if (chartChannel.socket === socket) {
                    chartChannel.socket = null;
                }

                chartChannel.connecting = null;
                rejectChartPending(new Error("EA WebSocket 连接已断开"));
                reject(new Error("EA WebSocket 连接失败"));
            };
            socket.addEventListener("close", onDown);
            socket.addEventListener("error", onDown);
        });
        return chartChannel.connecting;
    }

    // 图表通道同一时刻只允许一个在途请求：成帧协议按编号匹配应答，
    // 尾根循环、整表加载与历史补载若并发会互相顶替等待方，故串行排队。
    let chartRequestTail = Promise.resolve();

    function withChartRequestLock(task) {
        const run = chartRequestTail.then(task, task);
        chartRequestTail = run.then(
            () => undefined,
            () => undefined);
        return run;
    }

    async function fetchBarsWebSocket(count, startPos = 0) {
        return await withChartRequestLock(() => fetchBarsWebSocketLocked(count, startPos));
    }

    async function fetchBarsWebSocketLocked(count, startPos) {
        const socket = await ensureChartSocket();
        const id = `chart-${++chartChannel.sequence}`;
        let request = `/api/GetChartHistory?Symbol=${encodeURIComponent(state.symbol)}&Period=${encodeURIComponent(effectiveTimeframe())}&Count=${count}`;
        if (startPos > 0) {
            request += `&StartPos=${startPos}`;
        }
        return await new Promise((resolve, reject) => {
            const timer = window.setTimeout(() => {
                if (chartChannel.pending && chartChannel.pending.id === id) {
                    chartChannel.pending = null;
                }

                reject(new Error("EA WebSocket 响应超时"));
            }, 10000);
            chartChannel.pending = { id, resolve, reject, timer };
            try {
                socket.send(`${id}\n${request}`);
            } catch (error) {
                window.clearTimeout(timer);
                chartChannel.pending = null;
                reject(error);
            }
        });
    }

    async function fetchBars(count) {
        try {
            return await fetchBarsWebSocket(count);
        } catch {
            // EA 通道不可用时退回站点 HTTP 接口（数据经 MT5 MCP），保证图表仍可加载。
            return await fetchBarsHttp(count);
        }
    }

    // 取更早的一批 K 线：WebSocket 通道按已加载根数往回数（StartPos），
    // HTTP 兜底按当前最早一根的时间锚点（before）取其之前的一批。
    // 聚合周期下计数与锚点都针对日线源数据。
    async function fetchOlderBars(count) {
        const loadedCount = isAggregated() ? (state.sourceBars ?? []).length : state.bars.length;
        const earliest = isAggregated() ? state.sourceBars?.[0]?.time : state.bars[0]?.time;
        try {
            return await fetchBarsWebSocket(count, loadedCount);
        } catch {
            return await fetchBarsHttp(count, earliest);
        }
    }

    // 把新补载的更早 K 线拼到最前面，并按新增根数平移可见区，保证画面不跳。
    function applyHistoryPrepend(addedCount) {
        const range = chart.timeScale().getVisibleLogicalRange();
        applyAllSeries();
        if (range) {
            chart.timeScale().setVisibleLogicalRange({
                from: range.from + addedCount,
                to: range.to + addedCount
            });
        }
    }

    async function loadOlderHistory() {
        if (!state.symbol || state.loading || state.loadingHistory || state.historyExhausted || state.bars.length === 0) {
            return;
        }

        // 整表加载刚完成时的 fitContent 也会触发可见区事件，短暂冷却避免误触发补载。
        if (Date.now() - state.lastFullLoadAt < 1200) {
            return;
        }

        state.loadingHistory = true;
        const generation = state.generation;
        // 聚合周期下补载针对日线源数据：锚点取最早一根日线，批量也放大。
        const batchCount = isAggregated() ? 1000 : 300;
        const earliest = isAggregated() ? state.sourceBars[0].time : state.bars[0].time;
        try {
            let older = await fetchOlderBars(batchCount);
            if (generation !== state.generation) {
                return;
            }

            let fresh = older.filter((bar) => bar.time < earliest);
            if (fresh.length === 0) {
                // WS 通道若因 EA 尚未升级而忽略 StartPos，会返回最新一批、过滤后为零；
                // 再用 HTTP 锚点方式确认一次，仍无更早数据才判定到头。
                try {
                    older = await fetchBarsHttp(batchCount, earliest);
                } catch {
                    older = [];
                }

                if (generation !== state.generation) {
                    return;
                }

                fresh = older.filter((bar) => bar.time < earliest);
            }

            if (fresh.length === 0) {
                state.historyExhausted = true;
                return;
            }

            if (isAggregated()) {
                const oldDisplayCount = state.bars.length;
                state.sourceBars = fresh.concat(state.sourceBars);
                state.bars = math.aggregateBars(state.sourceBars, state.timeframe);
                applyHistoryPrepend(state.bars.length - oldDisplayCount);
            } else {
                state.bars = fresh.concat(state.bars);
                applyHistoryPrepend(fresh.length);
            }

            if (fresh.length < batchCount && older.length === fresh.length) {
                // 返回不足一整批且没有与已有数据重叠，说明更早的历史已经到头。
                state.historyExhausted = true;
            }
        } catch {
            // 补载失败不打扰用户，也不标记到头；下次再滚到左边缘时会重试。
        } finally {
            state.loadingHistory = false;
        }
    }

    // ===== 品种对比叠加：把另一品种的收盘价换算成相对涨跌幅（%）叠加到主图，
    // 使用独立的百分比价格标尺；数据走与主图相同的 WS 优先、HTTP 兜底通道 =====
    const compareStorageKey = "openorders.chartCompare";
    let compareSymbol = "";
    try {
        compareSymbol = window.localStorage.getItem(compareStorageKey) ?? "";
    } catch {
        compareSymbol = "";
    }

    let compareSeries = null;
    let compareSourceBars = [];

    async function fetchCompareWebSocketLocked(symbol, count) {
        const socket = await ensureChartSocket();
        const id = `chart-${++chartChannel.sequence}`;
        const request = `/api/GetChartHistory?Symbol=${encodeURIComponent(symbol)}&Period=${encodeURIComponent(effectiveTimeframe())}&Count=${count}`;
        return await new Promise((resolve, reject) => {
            const timer = window.setTimeout(() => {
                if (chartChannel.pending && chartChannel.pending.id === id) {
                    chartChannel.pending = null;
                }

                reject(new Error("EA WebSocket 响应超时"));
            }, 10000);
            chartChannel.pending = { id, resolve, reject, timer };
            try {
                socket.send(`${id}\n${request}`);
            } catch (error) {
                window.clearTimeout(timer);
                chartChannel.pending = null;
                reject(error);
            }
        });
    }

    async function fetchCompareHttp(symbol, count) {
        const url = `/api/market/chart-history?symbol=${encodeURIComponent(symbol)}&timeframe=${encodeURIComponent(effectiveTimeframe())}&count=${count}`;
        const response = await fetch(url, {
            cache: "no-store",
            credentials: "same-origin",
            headers: { Accept: "application/json" }
        });
        if (!response.ok) {
            throw new Error(`对比品种读取失败（HTTP ${response.status}）`);
        }

        const payload = await response.json().catch(() => null);
        return Array.isArray(payload) ? payload : [];
    }

    async function fetchCompareBars(symbol, count) {
        try {
            return await withChartRequestLock(() => fetchCompareWebSocketLocked(symbol, count));
        } catch {
            return await fetchCompareHttp(symbol, count);
        }
    }

    function ensureCompareSeries() {
        if (compareSeries) {
            return compareSeries;
        }

        compareSeries = chart.addSeries(LightweightCharts.LineSeries, {
            color: "#ff9800",
            lineWidth: 2,
            priceScaleId: "compare",
            lastValueVisible: true,
            priceLineVisible: false,
            priceFormat: { type: "percent", precision: 2, minMove: 0.01 }
        }, 0);
        return compareSeries;
    }

    // 把对比品种的原始 K 线换成以首根收盘为基准的百分比序列并写入对比序列。
    function applyCompareData() {
        if (!compareSeries) {
            return;
        }

        const display = isAggregated() ? math.aggregateBars(compareSourceBars, state.timeframe) : compareSourceBars;
        if (display.length === 0 || !display[0].close) {
            compareSeries.setData([]);
            return;
        }

        const base = display[0].close;
        compareSeries.setData(display.map((bar) => ({
            time: bar.time,
            value: (bar.close / base - 1) * 100
        })));
    }

    async function refreshCompare() {
        if (!compareSymbol || compareSymbol === state.symbol || !state.symbol) {
            compareSourceBars = [];
            if (compareSeries) {
                compareSeries.setData([]);
            }

            return;
        }

        const target = compareSymbol;
        const generation = state.generation;
        try {
            const bars = await fetchCompareBars(target, isAggregated() ? 1000 : 300);
            if (generation !== state.generation || target !== compareSymbol) {
                return;
            }

            compareSourceBars = Array.isArray(bars) ? bars : [];
            ensureCompareSeries();
            applyCompareData();
        } catch {
            // 对比数据失败不影响主图，静默忽略，下个周期再试。
        }
    }

    function setCompareSymbol(symbol) {
        compareSymbol = symbol || "";
        try {
            window.localStorage.setItem(compareStorageKey, compareSymbol);
        } catch {
            // 本地存储不可用时仅本次会话内生效。
        }

        if (!compareSymbol && compareSeries) {
            chart.removeSeries(compareSeries);
            compareSeries = null;
            compareSourceBars = [];
            return;
        }

        void refreshCompare();
    }

    async function loadFull() {
        if (!state.symbol || state.loading) {
            return;
        }

        state.loading = true;
        const generation = state.generation + 1;
        state.generation = generation;
        setStatus(`${state.symbol} · ${state.timeframe} · 正在加载 K 线…`);
        try {
            const rawBars = await fetchBars(isAggregated() ? 1000 : 300);
            if (generation !== state.generation) {
                return;
            }

            ingestBars(rawBars);
            state.historyExhausted = false;
            state.loadingHistory = false;
            if (state.bars.length === 0) {
                applyFull();
                setStatus(`${state.symbol} · ${state.timeframe} · 暂无 K 线数据`);
                return;
            }

            state.lastFullLoadAt = Date.now();
            applyFull();
            void refreshCompare();
            void loadPriceAlerts();
            setStatus(`${state.symbol} · ${state.timeframe} · MT5 行情`);
        } catch (error) {
            if (generation === state.generation) {
                setStatus(`K 线加载失败：${error.message}`);
            }
        } finally {
            if (generation === state.generation) {
                state.loading = false;
            }
        }
    }

    async function refreshTail() {
        if (!state.symbol || state.loading || state.tailRunning || document.hidden) {
            return false;
        }

        state.tailRunning = true;
        const generation = state.generation;
        try {
            const tail = await fetchBars(isAggregated() ? 10 : 5);
            if (generation !== state.generation || tail.length === 0 || state.bars.length === 0) {
                return true;
            }

            if (isAggregated()) {
                // 聚合周期：先把新日线并入源数据，再重新聚合，仅增量应用受影响的展示 K 线。
                const source = state.sourceBars ?? [];
                const lastDisplayTime = state.bars[state.bars.length - 1].time;
                tail.forEach((bar) => {
                    const lastSource = source[source.length - 1];
                    if (!lastSource || bar.time > lastSource.time) {
                        source.push(bar);
                    } else if (bar.time === lastSource.time) {
                        source[source.length - 1] = bar;
                    }
                });
                state.sourceBars = source;
                state.bars = math.aggregateBars(source, state.timeframe);
                const changedAggregated = state.bars.filter((bar) => bar.time >= lastDisplayTime);
                if (changedAggregated.length > 0) {
                    applyIncremental(changedAggregated, changedAggregated[0].time);
                }

                return true;
            }

            const lastTime = state.bars[state.bars.length - 1].time;
            const changed = [];
            tail.forEach((bar) => {
                if (bar.time > lastTime) {
                    state.bars.push(bar);
                    changed.push(bar);
                } else if (bar.time === lastTime) {
                    state.bars[state.bars.length - 1] = bar;
                    changed.push(bar);
                }
            });

            if (changed.length > 0) {
                applyIncremental(changed, changed[0].time);
            }

            return true;
        } catch {
            // 增量刷新失败不打扰用户，循环会退避后重试；整表加载失败才提示。
            return false;
        } finally {
            state.tailRunning = false;
        }
    }

    function currentSymbol() {
        return (symbolSelect?.value ?? "").trim();
    }

    function maybeSwitchSymbol() {
        const symbol = currentSymbol();
        if (symbol && symbol !== state.symbol) {
            state.symbol = symbol;
            state.bars = [];
            // 画线层在本函数首次同步执行时尚未初始化（脚本后面的画线段会自行加载一次），
            // 故只在画线层就绪后才在这里切换画线集。
            if (drawingsReady) {
                loadDrawings();
            }

            loadFull();
        }
    }

    symbolSelect?.addEventListener("change", maybeSwitchSymbol);
    window.setInterval(maybeSwitchSymbol, 1500);
    maybeSwitchSymbol();

    document.querySelectorAll(".chart-tf-btn").forEach((button) => {
        button.addEventListener("click", () => {
            const timeframe = button.dataset.tf ?? "H1";
            if (timeframe === state.timeframe) {
                return;
            }

            state.timeframe = timeframe;
            document.querySelectorAll(".chart-tf-btn[data-tf]").forEach((item) => {
                item.classList.toggle("active", item === button);
            });
            chart.timeScale().applyOptions({ timeVisible: !["D1", "W1", "MN"].includes(timeframe) });
            loadDrawings();
            loadFull();
        });
    });

    // 「十字光标」模式：开启后关闭触摸拖动的图表平移，单指拖动改为移动十字光标；
    // 光标本身恒为 Normal 模式（建图时设置），交点精确跟随指针/手指、不吸附 K 线；双指捏合缩放不受影响。
    // 选择记在 localStorage 里，下次打开页面保持上次状态。
    const cursorButton = document.getElementById("chartCursorBtn");
    let cursorMode = false;
    try {
        cursorMode = window.localStorage.getItem("openorders.chartCursorMode") === "1";
    } catch {
        cursorMode = false;
    }

    // 当前画线工具（trend / hline），null 表示不在画线模式；drawPending 是趋势线已点下的第一点；
    // drawPreview 是预览线自由端的原始像素位置（不经时间/价格换算，保证与光标严丝合缝重叠），
    // 跨重绘一直保留，直到定线、取消或切换工具才清掉，避免尾根刷新等重绘把预览冲掉。
    let drawTool = null;
    let drawPending = null;
    let drawPreview = null;
    // 音叉工具的第二个锚点（趋势类工具只用 drawPending 一个待定点）。
    let drawPending2 = null;
    // 测量工具的结果（不保存，仅本次查看）：{ p1, p2 }。
    let measureResult = null;

    // 统一计算图表的拖动行为：十字光标模式下触摸拖动让给光标；画线模式下鼠标拖动也要让给点选，
    // 避免点选画线时图表跟着平移。
    function applyInteractionOptions() {
        chart.applyOptions({
            handleScroll: {
                mouseWheel: true,
                pressedMouseMove: drawTool === null,
                horzTouchDrag: !cursorMode && drawTool === null,
                vertTouchDrag: !cursorMode && drawTool === null
            }
        });
    }

    function applyCursorMode() {
        applyInteractionOptions();
        cursorButton?.classList.toggle("active", cursorMode);
        cursorButton?.setAttribute("aria-pressed", cursorMode ? "true" : "false");
    }

    cursorButton?.addEventListener("click", () => {
        cursorMode = !cursorMode;
        try {
            window.localStorage.setItem("openorders.chartCursorMode", cursorMode ? "1" : "0");
        } catch {
            // 浏览器禁用本地存储时仅本次会话内生效，不报错。
        }

        applyCursorMode();
    });
    applyCursorMode();

    // 向左拖动接近已加载数据的左边缘时，自动补载更早一批 K 线；可见区变化时画线层也要跟着重绘。
    chart.timeScale().subscribeVisibleLogicalRangeChange((range) => {
        redrawDrawings();
        if (range && range.from < 10) {
            loadOlderHistory();
        }
    });

    function delay(milliseconds) {
        return new Promise((resolve) => window.setTimeout(resolve, milliseconds));
    }

    // ===== 工具栏菜单（指标 / 画线）=====
    // 点按钮展开对应菜单，点页面其它区域收起；两个菜单互斥。
    function setupChartMenu(buttonId, menuId) {
        const button = document.getElementById(buttonId);
        const menu = document.getElementById(menuId);
        if (!button || !menu) {
            return;
        }

        button.addEventListener("click", (event) => {
            event.stopPropagation();
            const willOpen = menu.hidden;
            document.querySelectorAll(".chart-menu").forEach((item) => {
                item.hidden = true;
            });
            document.querySelectorAll("[aria-haspopup='true']").forEach((item) => {
                item.setAttribute("aria-expanded", "false");
            });
            menu.hidden = !willOpen;
            button.setAttribute("aria-expanded", willOpen ? "true" : "false");
        });
        menu.addEventListener("click", (event) => event.stopPropagation());
    }

    setupChartMenu("chartStudiesBtn", "chartStudiesMenu");
    setupChartMenu("chartCompareBtn", "chartCompareMenu");
    setupChartMenu("chartAlertBtn", "chartAlertMenu");
    document.addEventListener("click", () => {
        document.querySelectorAll(".chart-menu").forEach((item) => {
            item.hidden = true;
        });
        document.querySelectorAll("[aria-haspopup='true']").forEach((item) => {
            item.setAttribute("aria-expanded", "false");
        });
    });

    // ===== 指标开关 =====
    document.querySelectorAll("[data-study]").forEach((checkbox) => {
        checkbox.checked = activeStudies.has(checkbox.dataset.study);
        checkbox.addEventListener("change", () => {
            if (checkbox.checked) {
                activeStudies.add(checkbox.dataset.study);
            } else {
                activeStudies.delete(checkbox.dataset.study);
            }

            try {
                window.localStorage.setItem(studyStorageKey, JSON.stringify([...activeStudies]));
            } catch {
                // 本地存储不可用时仅本次会话内生效。
            }

            syncStudySeries();
            applyAllSeries();
        });
    });

    // ===== 指标参数设置面板 =====
    // 给带参数定义的指标在其菜单标签后加齿轮按钮，点开浮层改参数；
    // 应用后立即重算生效并存 localStorage；恢复默认清除该指标的自定义值。
    const studiesMenuEl = document.getElementById("chartStudiesMenu");
    const settingsPanel = document.createElement("div");
    settingsPanel.className = "chart-study-settings";
    settingsPanel.hidden = true;
    studiesMenuEl?.parentElement?.appendChild(settingsPanel);
    settingsPanel.addEventListener("click", (event) => event.stopPropagation());
    let settingsKey = null;

    function closeStudySettings() {
        settingsPanel.hidden = true;
        settingsKey = null;
    }

    function openStudySettings(key) {
        const defs = STUDY_PARAM_DEFS[key];
        if (!defs) {
            return;
        }

        settingsKey = key;
        const current = sp(key);
        const labelEl = document.querySelector(`[data-study="${key}"]`)?.closest("label");
        settingsPanel.innerHTML = "";
        const head = document.createElement("div");
        head.className = "chart-study-settings-title";
        head.textContent = `${labelEl ? labelEl.textContent.replace("⚙", "").trim() : key} · 参数`;
        settingsPanel.appendChild(head);
        defs.forEach((param) => {
            const row = document.createElement("label");
            row.className = "chart-study-settings-row";
            const caption = document.createElement("span");
            caption.textContent = param.label;
            const input = document.createElement("input");
            input.type = "number";
            input.min = param.min;
            input.max = param.max;
            input.step = param.step ?? 1;
            input.value = current[param.name];
            input.dataset.paramName = param.name;
            row.append(caption, input);
            settingsPanel.appendChild(row);
        });
        const actions = document.createElement("div");
        actions.className = "chart-study-settings-actions";
        const resetButton = document.createElement("button");
        resetButton.type = "button";
        resetButton.textContent = "恢复默认";
        resetButton.addEventListener("click", () => {
            delete savedStudyParams[settingsKey];
            persistStudyParams();
            rebuildStudyParams();
            applyAllSeries();
            openStudySettings(settingsKey);
        });
        const applyButton = document.createElement("button");
        applyButton.type = "button";
        applyButton.textContent = "应用";
        applyButton.addEventListener("click", () => {
            const values = {};
            settingsPanel.querySelectorAll("input[data-param-name]").forEach((input) => {
                const param = defs.find((item) => item.name === input.dataset.paramName);
                let value = Number.parseFloat(input.value);
                if (!Number.isFinite(value)) {
                    value = param.def;
                }

                value = Math.min(param.max, Math.max(param.min, value));
                if ((param.step ?? 1) >= 1) {
                    value = Math.round(value);
                }

                values[param.name] = value;
            });
            savedStudyParams[settingsKey] = values;
            persistStudyParams();
            rebuildStudyParams();
            closeStudySettings();
            applyAllSeries();
        });
        const closeButton = document.createElement("button");
        closeButton.type = "button";
        closeButton.textContent = "关闭";
        closeButton.addEventListener("click", closeStudySettings);
        actions.append(resetButton, applyButton, closeButton);
        settingsPanel.appendChild(actions);
        settingsPanel.hidden = false;
        document.querySelectorAll(".chart-menu").forEach((item) => {
            item.hidden = true;
        });
    }

    document.querySelectorAll("[data-study]").forEach((checkbox) => {
        const key = checkbox.dataset.study;
        if (!STUDY_PARAM_DEFS[key]) {
            return;
        }

        const gear = document.createElement("button");
        gear.type = "button";
        gear.className = "study-gear";
        gear.textContent = "⚙";
        gear.title = "设置参数";
        gear.addEventListener("click", (event) => {
            event.preventDefault();
            event.stopPropagation();
            openStudySettings(key);
        });
        checkbox.closest("label")?.appendChild(gear);
    });

    // ===== 对比品种菜单接线：选项与下单表单的品种下拉保持一致 =====
    const compareSelect = document.getElementById("compareSymbolSelect");
    if (compareSelect) {
        const symbolSelect = document.getElementById("Symbol");
        const emptyOption = document.createElement("option");
        emptyOption.value = "";
        emptyOption.textContent = "（不叠加）";
        compareSelect.appendChild(emptyOption);
        if (symbolSelect) {
            [...symbolSelect.options].forEach((option) => {
                const cloned = document.createElement("option");
                cloned.value = option.value;
                cloned.textContent = option.textContent;
                compareSelect.appendChild(cloned);
            });
        }

        compareSelect.value = compareSymbol;
        compareSelect.addEventListener("change", () => setCompareSymbol(compareSelect.value));
        document.getElementById("compareClearButton")?.addEventListener("click", () => {
            compareSelect.value = "";
            setCompareSymbol("");
        });
        // 对比线低频刷新即可（30 秒），与主图尾根循环互不干扰。
        window.setInterval(() => {
            if (compareSymbol && !document.hidden) {
                void refreshCompare();
            }
        }, 30000);
    }

    // ===== 价格提醒：增删查走站点接口，当前品种的活跃提醒在主图上画橙色虚线价格线 =====
    let priceAlerts = [];
    let alertPriceLines = [];

    function syncAlertLines() {
        alertPriceLines.forEach((line) => candleSeries.removePriceLine(line));
        alertPriceLines = [];
        priceAlerts
            .filter((alert) => alert.isActive && alert.symbol === state.symbol)
            .forEach((alert) => {
                alertPriceLines.push(candleSeries.createPriceLine({
                    price: Number(alert.targetPrice),
                    color: "rgba(255, 152, 0, 0.9)",
                    lineWidth: 1,
                    lineStyle: 2,
                    axisLabelVisible: true,
                    title: `提醒${alert.condition === "Above" ? "↑" : "↓"}`
                }));
            });
    }

    function renderAlertList() {
        const listEl = document.getElementById("alertList");
        if (!listEl) {
            return;
        }

        listEl.innerHTML = "";
        if (priceAlerts.length === 0) {
            const empty = document.createElement("div");
            empty.className = "chart-alert-empty";
            empty.textContent = "暂无提醒";
            listEl.appendChild(empty);
            return;
        }

        priceAlerts.forEach((alert) => {
            const row = document.createElement("div");
            row.className = "chart-alert-row";
            const text = document.createElement("span");
            text.textContent = `${alert.symbol} ${alert.condition === "Above" ? "≥" : "≤"} ${formatPrice(Number(alert.targetPrice))}${alert.isActive ? "" : "（已触发）"}${alert.note ? ` · ${alert.note}` : ""}`;
            const del = document.createElement("button");
            del.type = "button";
            del.className = "chart-alert-del";
            del.textContent = "✕";
            del.title = "删除提醒";
            del.addEventListener("click", () => {
                void deletePriceAlert(alert.id);
            });
            row.append(text, del);
            listEl.appendChild(row);
        });
    }

    async function loadPriceAlerts() {
        try {
            const response = await fetch("/api/price-alerts", {
                cache: "no-store",
                credentials: "same-origin",
                headers: { Accept: "application/json" }
            });
            if (!response.ok) {
                return;
            }

            const payload = await response.json().catch(() => null);
            priceAlerts = Array.isArray(payload) ? payload : [];
            renderAlertList();
            syncAlertLines();
        } catch {
            // 提醒读取失败不影响图表主流程，下个周期再试。
        }
    }

    async function deletePriceAlert(id) {
        try {
            await fetch(`/api/price-alerts/${id}`, { method: "DELETE", credentials: "same-origin" });
        } catch {
            // 删除失败时以服务器列表为准刷新。
        }

        await loadPriceAlerts();
    }

    document.getElementById("chartAlertBtn")?.addEventListener("click", () => {
        const priceInput = document.getElementById("alertPriceInput");
        const last = state.bars[state.bars.length - 1];
        if (priceInput && last && !priceInput.value) {
            priceInput.value = last.close;
        }

        void loadPriceAlerts();
    });
    document.getElementById("alertAddButton")?.addEventListener("click", async () => {
        const priceInput = document.getElementById("alertPriceInput");
        const conditionSelect = document.getElementById("alertConditionSelect");
        const noteInput = document.getElementById("alertNoteInput");
        const price = Number.parseFloat(priceInput?.value ?? "");
        if (!state.symbol || !Number.isFinite(price) || price <= 0) {
            setStatus("请先输入有效的提醒价格。");
            return;
        }

        try {
            const response = await fetch("/api/price-alerts", {
                method: "POST",
                credentials: "same-origin",
                headers: { "Content-Type": "application/json", Accept: "application/json" },
                body: JSON.stringify({
                    symbol: state.symbol,
                    condition: conditionSelect?.value ?? "Above",
                    targetPrice: price,
                    note: noteInput?.value ?? ""
                })
            });
            const payload = await response.json().catch(() => null);
            if (!response.ok) {
                setStatus(`添加提醒失败：${payload?.error ?? `HTTP ${response.status}`}`);
                return;
            }

            if (noteInput) {
                noteInput.value = "";
            }

            setStatus(`已添加提醒：${state.symbol} ${conditionSelect?.value === "Below" ? "低于" : "高于"} ${formatPrice(price)} 时微信通知`);
            await loadPriceAlerts();
        } catch (error) {
            setStatus(`添加提醒失败：${error.message}`);
        }
    });
    window.setInterval(() => {
        if (!document.hidden) {
            void loadPriceAlerts();
        }
    }, 30000);

    // ===== TradingView 式附加组件：图例、报价、图表类型、底部栏、截图与全屏 =====
    const legendSymbol = document.getElementById("legendSymbol");
    const legendOhlc = document.getElementById("legendOhlc");
    const legendSell = document.getElementById("legendSell");
    const legendBuy = document.getElementById("legendBuy");
    const legendSpread = document.getElementById("legendSpread");

    // 图例价格的小数位：日元对 3 位、大数值 2 位、其余 5 位。
    function priceDigits() {
        if (state.symbol.includes("JPY")) {
            return 3;
        }

        const last = state.bars[state.bars.length - 1];
        return last && last.close >= 100 ? 2 : 5;
    }

    function formatQuote(value) {
        return Number.isFinite(value) ? value.toFixed(priceDigits()) : "--";
    }

    // 图例：品种 · 周期 + 当前（悬停或最新）K 线的开高低收与涨跌幅。
    function updateLegend(bar) {
        if (!legendSymbol || !bar) {
            return;
        }

        legendSymbol.textContent = `${state.symbol} · ${state.timeframe}`;
        const change = bar.close - bar.open;
        const percent = bar.open ? change / bar.open * 100 : 0;
        const cls = change >= 0 ? "up" : "down";
        const sign = change >= 0 ? "+" : "-";
        legendOhlc.innerHTML = `开 <b>${formatQuote(bar.open)}</b> 高 <b>${formatQuote(bar.high)}</b> 低 <b>${formatQuote(bar.low)}</b> 收 <b>${formatQuote(bar.close)}</b> <b class="${cls}">${sign}${formatQuote(Math.abs(change))} (${sign}${Math.abs(percent).toFixed(2)}%)</b>`;
    }

    chart.subscribeCrosshairMove((param) => {
        const data = param && param.seriesData ? param.seriesData.get(candleSeries) : undefined;
        updateLegend(data || state.bars[state.bars.length - 1]);
    });

    // 图例买卖价：每 2 秒从报价接口刷新（页面不可见时跳过）；点按钮打开发仓面板。
    async function refreshQuote() {
        if (!legendSell || !state.symbol || document.hidden) {
            return;
        }

        try {
            const response = await fetch(`/api/market/quote?symbol=${encodeURIComponent(state.symbol)}`, {
                cache: "no-store",
                credentials: "same-origin",
                headers: { Accept: "application/json" }
            });
            if (!response.ok) {
                return;
            }

            const quote = await response.json();
            if (quote.symbol !== state.symbol) {
                return;
            }

            legendSell.textContent = formatQuote(quote.bid);
            legendBuy.textContent = formatQuote(quote.ask);
            legendSpread.textContent = formatQuote(quote.ask - quote.bid);
        } catch (error) {
            // 报价刷新失败不打扰图表，下个周期再试。
        }
    }

    window.setInterval(refreshQuote, 2000);

    function openOrderDock() {
        const panel = document.getElementById("orderPanel");
        if (panel && panel.hidden) {
            document.querySelector("[data-dock-toggle=\"order\"]")?.click();
        }
    }

    legendSell?.addEventListener("click", openOrderDock);
    legendBuy?.addEventListener("click", openOrderDock);

    // 图表类型：蜡烛 / 美国线 / 平均K线 / 线图 / 面积图。美国线用独立的柱线序列，
    // 线与面积共用一个附加序列（收盘价）；平均K线仍用蜡烛序列，只是喂平滑后的 K 线。切换时重建附加序列。
    let altSeries = null;
    let barSeries = null;
    let chartType = "candles";
    try {
        chartType = window.localStorage.getItem("openorders.chartType") || "candles";
    } catch (error) {
        chartType = "candles";
    }

    function closeData() {
        return state.bars.map((bar) => ({ time: bar.time, value: bar.close }));
    }

    // 当前实际喂给蜡烛序列的 K 线：平均K线类型下为平滑后的数据，其余类型为原始数据。
    function displayBars() {
        return chartType === "heikin" ? math.heikinAshiBars(state.bars) : state.bars;
    }

    function setChartType(type) {
        chartType = type;
        document.querySelectorAll("[data-chart-type]").forEach((button) => {
            button.classList.toggle("active", button.dataset.chartType === type);
        });
        try {
            window.localStorage.setItem("openorders.chartType", type);
        } catch (error) {
        }

        if (altSeries) {
            chart.removeSeries(altSeries);
            lastAppliedTime.delete(altSeries);
            altSeries = null;
        }

        if (barSeries) {
            chart.removeSeries(barSeries);
            lastAppliedTime.delete(barSeries);
            barSeries = null;
        }

        candleSeries.applyOptions({ visible: type === "candles" || type === "heikin" });
        if (type === "line") {
            altSeries = chart.addSeries(LightweightCharts.LineSeries, { ...lineOptions, color: "#6ea8fe" }, 0);
        } else if (type === "area") {
            altSeries = chart.addSeries(LightweightCharts.AreaSeries, {
                lineColor: "#6ea8fe",
                topColor: "rgba(110, 168, 254, 0.4)",
                bottomColor: "rgba(110, 168, 254, 0.02)",
                lineWidth: 2,
                priceLineVisible: false,
                lastValueVisible: true,
                crosshairMarkerVisible: true
            }, 0);
        } else if (type === "bars") {
            barSeries = chart.addSeries(LightweightCharts.BarSeries, {
                upColor,
                downColor,
                priceLineVisible: false,
                lastValueVisible: true
            }, 0);
        }

        if (altSeries) {
            setLineData(altSeries, closeData());
        }

        if (barSeries) {
            setLineData(barSeries, state.bars);
        }

        // 蜡烛序列按新类型重喂数据（平均K线喂平滑数据）；此处不能调 applyAllSeries，
        // 它依赖的画线层在本段之后才初始化，页面初始化恢复类型时会踩未初始化状态。
        candleSeries.setData(displayBars());
    }

    document.querySelectorAll("[data-chart-type]").forEach((button) => {
        button.addEventListener("click", () => setChartType(button.dataset.chartType));
    });
    if (chartType !== "candles") {
        setChartType(chartType);
    }

    // 底部范围栏：按天数回看，或显示全部。
    document.querySelectorAll("[data-range-days]").forEach((button) => {
        button.addEventListener("click", () => {
            if (!state.bars.length) {
                return;
            }

            const days = Number(button.dataset.rangeDays);
            const lastTime = state.bars[state.bars.length - 1].time;
            if (days <= 0) {
                chart.timeScale().fitContent();
            } else {
                chart.timeScale().setVisibleRange({ from: lastTime - days * 86400, to: lastTime });
            }
        });
    });

    // 底部坐标栏：百分比 / 对数 / 自动缩放。
    const pctButton = document.getElementById("chartPctBtn");
    const logButton = document.getElementById("chartLogBtn");
    const autoButton = document.getElementById("chartAutoBtn");
    let scaleMode = "normal";
    let autoScale = true;

    function applyScaleMode() {
        const mode = scaleMode === "percent"
            ? LightweightCharts.PriceScaleMode.Percentage
            : scaleMode === "log"
                ? LightweightCharts.PriceScaleMode.Logarithmic
                : LightweightCharts.PriceScaleMode.Normal;
        chart.priceScale("right").applyOptions({ mode });
        pctButton?.classList.toggle("active", scaleMode === "percent");
        logButton?.classList.toggle("active", scaleMode === "log");
    }

    pctButton?.addEventListener("click", () => {
        scaleMode = scaleMode === "percent" ? "normal" : "percent";
        applyScaleMode();
    });
    logButton?.addEventListener("click", () => {
        scaleMode = scaleMode === "log" ? "normal" : "log";
        applyScaleMode();
    });
    autoButton?.addEventListener("click", () => {
        autoScale = !autoScale;
        chart.priceScale("right").applyOptions({ autoScale });
        autoButton.classList.toggle("active", autoScale);
    });

    // 截图：图表截图与画线层合成后下载为 PNG。
    document.getElementById("chartShotBtn")?.addEventListener("click", () => {
        const shot = chart.takeScreenshot();
        const merged = document.createElement("canvas");
        merged.width = shot.width;
        merged.height = shot.height;
        const ctx = merged.getContext("2d");
        ctx.drawImage(shot, 0, 0);
        const layer = container.querySelector(".chart-draw-layer");
        if (layer) {
            ctx.drawImage(layer, 0, 0, merged.width, merged.height);
        }

        const link = document.createElement("a");
        link.download = `${state.symbol || "chart"}-${state.timeframe}.png`;
        link.href = merged.toDataURL("image/png");
        link.click();
    });

    // 全屏：整个工作区进入全屏，图表随容器尺寸自动调整。
    document.getElementById("chartFullBtn")?.addEventListener("click", () => {
        if (document.fullscreenElement) {
            document.exitFullscreen().catch(() => {});
        } else {
            document.getElementById("tradingWorkspace")?.requestFullscreen?.().catch(() => {});
        }
    });

    // ===== 画线（趋势线 / 射线 / 水平线 / 矩形 / 斐波那契）=====
    // 画线按「品种 + 周期」存 localStorage；用一块覆盖在图表上的透明 canvas 绘制，
    // 坐标经图表的时间轴/价格轴换算，缩放、平移和新数据到达时都会重绘。
    const drawLayer = document.createElement("canvas");
    drawLayer.className = "chart-draw-layer";
    container.appendChild(drawLayer);
    const drawContext = drawLayer.getContext("2d");
    let drawings = [];
    drawingsReady = true;

    function drawingsStorageKey() {
        return `openorders.drawings.${state.symbol}.${state.timeframe}`;
    }

    function loadDrawings() {
        drawings = [];
        drawPending = null;
        drawPending2 = null;
        drawPreview = null;
        measureResult = null;
        try {
            const parsed = JSON.parse(window.localStorage.getItem(drawingsStorageKey()) ?? "[]");
            if (Array.isArray(parsed)) {
                drawings = parsed.filter((item) => item && [
                    "hline", "trend", "ray", "rect", "fib",
                    "channel", "fibext", "fibfan", "pitchfork", "regression", "text", "arrow", "ellipse"
                ].includes(item.type));
            }
        } catch {
            drawings = [];
        }

        redrawDrawings();
    }

    function saveDrawings() {
        try {
            window.localStorage.setItem(drawingsStorageKey(), JSON.stringify(drawings));
        } catch {
            // 本地存储不可用时画线仅本次会话内保留。
        }
    }

    function formatPrice(price) {
        return Math.abs(price) >= 10 ? price.toFixed(2) : price.toFixed(5);
    }

    // 射线：从第一点出发、穿过第二点并延伸到图表边缘。
    function drawRay(p1, p2) {
        const timeScale = chart.timeScale();
        const x1 = timeScale.timeToCoordinate(p1.time);
        const y1 = candleSeries.priceToCoordinate(p1.price);
        const x2 = timeScale.timeToCoordinate(p2.time);
        const y2 = candleSeries.priceToCoordinate(p2.price);
        if (x1 === null || y1 === null || x2 === null || y2 === null) {
            return;
        }

        const dx = x2 - x1;
        const dy = y2 - y1;
        if (dx === 0 && dy === 0) {
            return;
        }

        let t = Number.POSITIVE_INFINITY;
        if (dx > 0) {
            t = Math.min(t, (container.clientWidth - x1) / dx);
        } else if (dx < 0) {
            t = Math.min(t, -x1 / dx);
        }

        if (dy > 0) {
            t = Math.min(t, (container.clientHeight - y1) / dy);
        } else if (dy < 0) {
            t = Math.min(t, -y1 / dy);
        }

        drawContext.strokeStyle = "#f7b924";
        drawContext.lineWidth = 2;
        drawContext.setLineDash([]);
        drawContext.beginPath();
        drawContext.moveTo(x1, y1);
        drawContext.lineTo(x1 + dx * t, y1 + dy * t);
        drawContext.stroke();
        drawContext.fillStyle = "#f7b924";
        drawContext.beginPath();
        drawContext.arc(x1, y1, 3, 0, Math.PI * 2);
        drawContext.fill();
    }

    // 沿方向向量从 (x, y) 画一条延伸到图表边缘的射线（扇形/音叉共用）。
    function strokeRayToEdge(x, y, dx, dy, color, dashed) {
        if (dx === 0 && dy === 0) {
            return;
        }

        let t = Number.POSITIVE_INFINITY;
        if (dx > 0) {
            t = Math.min(t, (container.clientWidth - x) / dx);
        } else if (dx < 0) {
            t = Math.min(t, -x / dx);
        }

        if (dy > 0) {
            t = Math.min(t, (container.clientHeight - y) / dy);
        } else if (dy < 0) {
            t = Math.min(t, -y / dy);
        }

        drawContext.strokeStyle = color;
        drawContext.lineWidth = 1.5;
        drawContext.setLineDash(dashed ? [6, 4] : []);
        drawContext.beginPath();
        drawContext.moveTo(x, y);
        drawContext.lineTo(x + dx * t, y + dy * t);
        drawContext.stroke();
        drawContext.setLineDash([]);
    }

    // 箭头线：直线加第二点处的实心箭头（像素坐标）。
    function drawArrowCoords(x1, y1, x2, y2) {
        if (x1 === null || y1 === null || x2 === null || y2 === null) {
            return;
        }

        drawContext.strokeStyle = "#f7b924";
        drawContext.fillStyle = "#f7b924";
        drawContext.lineWidth = 2;
        drawContext.setLineDash([]);
        drawContext.beginPath();
        drawContext.moveTo(x1, y1);
        drawContext.lineTo(x2, y2);
        drawContext.stroke();
        const angle = Math.atan2(y2 - y1, x2 - x1);
        const headLength = 13;
        const headAngle = 0.42;
        drawContext.beginPath();
        drawContext.moveTo(x2, y2);
        drawContext.lineTo(x2 - headLength * Math.cos(angle - headAngle), y2 - headLength * Math.sin(angle - headAngle));
        drawContext.lineTo(x2 - headLength * Math.cos(angle + headAngle), y2 - headLength * Math.sin(angle + headAngle));
        drawContext.closePath();
        drawContext.fill();
    }

    // 矩形：两对角像素坐标，半透明填充加边框。
    function drawRectCoords(x1, y1, x2, y2, dashed) {
        if (x1 === null || y1 === null || x2 === null || y2 === null) {
            return;
        }

        drawContext.fillStyle = "rgba(110, 168, 254, 0.08)";
        drawContext.strokeStyle = "#6ea8fe";
        drawContext.lineWidth = 1.5;
        drawContext.setLineDash(dashed ? [6, 4] : []);
        drawContext.beginPath();
        drawContext.rect(Math.min(x1, x2), Math.min(y1, y2), Math.abs(x2 - x1), Math.abs(y2 - y1));
        drawContext.fill();
        drawContext.stroke();
        drawContext.setLineDash([]);
    }

    const FIB_LEVELS = [0, 0.236, 0.382, 0.5, 0.618, 0.786, 1];
    const FIB_COLORS = ["#f23645", "#ff9800", "#fdd835", "#089981", "#2962ff", "#9c27b0", "#787b86"];

    // 斐波那契回撤：在像素横区间内按两端价格画各档位水平线与标签。
    function drawFibCoords(fromX, toX, price1, price2, dashed) {
        FIB_LEVELS.forEach((level, index) => {
            const price = price1 + (price2 - price1) * level;
            const y = candleSeries.priceToCoordinate(price);
            if (y === null) {
                return;
            }

            drawContext.strokeStyle = FIB_COLORS[index];
            drawContext.lineWidth = 1;
            drawContext.setLineDash(dashed ? [5, 4] : []);
            drawContext.beginPath();
            drawContext.moveTo(fromX, y);
            drawContext.lineTo(toX, y);
            drawContext.stroke();
            drawContext.setLineDash([]);
            drawContext.fillStyle = FIB_COLORS[index];
            drawContext.font = "11px sans-serif";
            drawContext.fillText(`${(level * 100).toFixed(1)} ${formatPrice(price)}`, fromX + 2, y - 3);
        });
    }

    function redrawDrawings() {
        const width = container.clientWidth;
        const height = container.clientHeight;
        if (!width || !height || !drawContext) {
            return;
        }

        const ratio = window.devicePixelRatio || 1;
        if (drawLayer.width !== Math.round(width * ratio) || drawLayer.height !== Math.round(height * ratio)) {
            drawLayer.width = Math.round(width * ratio);
            drawLayer.height = Math.round(height * ratio);
        }

        drawContext.setTransform(ratio, 0, 0, ratio, 0, 0);
        drawContext.clearRect(0, 0, width, height);
        const timeScale = chart.timeScale();

        const drawHline = (price) => {
            const y = candleSeries.priceToCoordinate(price);
            if (y === null) {
                return;
            }

            drawContext.strokeStyle = "#6ea8fe";
            drawContext.lineWidth = 2;
            drawContext.beginPath();
            drawContext.moveTo(0, y);
            drawContext.lineTo(width, y);
            drawContext.stroke();
            drawContext.fillStyle = "#6ea8fe";
            drawContext.font = "11px sans-serif";
            drawContext.fillText(formatPrice(price), 6, Math.max(11, y - 5));
        };
        const drawTrend = (first, second, dashed) => {
            const x1 = timeScale.timeToCoordinate(first.time);
            const y1 = candleSeries.priceToCoordinate(first.price);
            const x2 = timeScale.timeToCoordinate(second.time);
            const y2 = candleSeries.priceToCoordinate(second.price);
            if (x1 === null || y1 === null || x2 === null || y2 === null) {
                return;
            }

            drawContext.strokeStyle = "#f7b924";
            drawContext.lineWidth = 2;
            drawContext.setLineDash(dashed ? [6, 4] : []);
            drawContext.beginPath();
            drawContext.moveTo(x1, y1);
            drawContext.lineTo(x2, y2);
            drawContext.stroke();
            drawContext.setLineDash([]);
            drawContext.fillStyle = "#f7b924";
            [ [x1, y1], [x2, y2] ].forEach(([x, y]) => {
                drawContext.beginPath();
                drawContext.arc(x, y, 3, 0, Math.PI * 2);
                drawContext.fill();
            });
        };
        const drawSegment = (x1, y1, x2, y2, color, width, dashed) => {
            if (x1 === null || y1 === null || x2 === null || y2 === null) {
                return;
            }

            drawContext.strokeStyle = color;
            drawContext.lineWidth = width || 1.5;
            drawContext.setLineDash(dashed ? [6, 4] : []);
            drawContext.beginPath();
            drawContext.moveTo(x1, y1);
            drawContext.lineTo(x2, y2);
            drawContext.stroke();
            drawContext.setLineDash([]);
        };

        drawings.forEach((item) => {
            if (item.type === "hline") {
                drawHline(item.price);
            } else if (item.type === "trend" && item.p1 && item.p2) {
                drawTrend(item.p1, item.p2, false);
            } else if (item.type === "ray" && item.p1 && item.p2) {
                drawRay(item.p1, item.p2);
            } else if (item.type === "rect" && item.p1 && item.p2) {
                drawRectCoords(
                    timeScale.timeToCoordinate(item.p1.time),
                    candleSeries.priceToCoordinate(item.p1.price),
                    timeScale.timeToCoordinate(item.p2.time),
                    candleSeries.priceToCoordinate(item.p2.price),
                    false);
            } else if (item.type === "fib" && item.p1 && item.p2) {
                const x1 = timeScale.timeToCoordinate(item.p1.time);
                const x2 = timeScale.timeToCoordinate(item.p2.time);
                if (x1 !== null && x2 !== null) {
                    drawFibCoords(Math.min(x1, x2), Math.max(x1, x2), item.p1.price, item.p2.price, false);
                }
            } else if (item.type === "channel" && item.p1 && item.p2) {
                // 平行通道：主线加按落线时算好的上下偏移平移出的两条平行线，中间淡填充。
                const x1 = timeScale.timeToCoordinate(item.p1.time);
                const x2 = timeScale.timeToCoordinate(item.p2.time);
                const up1 = candleSeries.priceToCoordinate(item.p1.price + (item.offUp || 0));
                const up2 = candleSeries.priceToCoordinate(item.p2.price + (item.offUp || 0));
                const dn1 = candleSeries.priceToCoordinate(item.p1.price - (item.offDown || 0));
                const dn2 = candleSeries.priceToCoordinate(item.p2.price - (item.offDown || 0));
                if (x1 !== null && x2 !== null && up1 !== null && dn2 !== null) {
                    drawContext.fillStyle = "rgba(186, 104, 200, 0.07)";
                    drawContext.beginPath();
                    drawContext.moveTo(x1, up1);
                    drawContext.lineTo(x2, up2);
                    drawContext.lineTo(x2, dn2);
                    drawContext.lineTo(x1, dn1);
                    drawContext.closePath();
                    drawContext.fill();
                }

                drawSegment(x1, candleSeries.priceToCoordinate(item.p1.price), x2, candleSeries.priceToCoordinate(item.p2.price), "#ba68c8", 1.5, true);
                drawSegment(x1, up1, x2, up2, "#ba68c8", 1.5, false);
                drawSegment(x1, dn1, x2, dn2, "#ba68c8", 1.5, false);
            } else if (item.type === "fibext" && item.p1 && item.p2) {
                // 斐波扩展：以两点腿长为单位，从第二点起向右画 0/0.618/1/1.618/2.618 档位。
                const x2 = timeScale.timeToCoordinate(item.p2.time);
                const leg = item.p2.price - item.p1.price;
                if (x2 !== null) {
                    [0, 0.618, 1, 1.618, 2.618].forEach((level, index) => {
                        const price = item.p2.price + leg * level;
                        const y = candleSeries.priceToCoordinate(price);
                        if (y === null) {
                            return;
                        }

                        const color = FIB_COLORS[Math.min(index + 2, FIB_COLORS.length - 1)];
                        drawSegment(x2, y, width, y, color, 1, level === 0);
                        drawContext.fillStyle = color;
                        drawContext.font = "11px sans-serif";
                        drawContext.fillText(`${level} ${formatPrice(price)}`, x2 + 4, y - 3);
                    });
                }
            } else if (item.type === "fibfan" && item.p1 && item.p2) {
                // 斐波扇形：从第一点出发，穿过第二点横坐标处各比例价格点的射线束。
                const x1 = timeScale.timeToCoordinate(item.p1.time);
                const y1 = candleSeries.priceToCoordinate(item.p1.price);
                const x2 = timeScale.timeToCoordinate(item.p2.time);
                if (x1 !== null && y1 !== null && x2 !== null && x2 !== x1) {
                    [0, 0.382, 0.5, 0.618, 1].forEach((level, index) => {
                        const targetPrice = item.p1.price + (item.p2.price - item.p1.price) * level;
                        const y2 = candleSeries.priceToCoordinate(targetPrice);
                        if (y2 === null) {
                            return;
                        }

                        strokeRayToEdge(x1, y1, x2 - x1, y2 - y1, FIB_COLORS[Math.min(index + 1, FIB_COLORS.length - 1)], false);
                    });
                }
            } else if (item.type === "pitchfork" && item.p1 && item.p2 && item.p3) {
                // 安德鲁音叉：中线从第一点穿过后两点中点，两条平行线分别过后两点（像素空间同向）。
                const ax = timeScale.timeToCoordinate(item.p1.time);
                const ay = candleSeries.priceToCoordinate(item.p1.price);
                const bx = timeScale.timeToCoordinate(item.p2.time);
                const by = candleSeries.priceToCoordinate(item.p2.price);
                const cx = timeScale.timeToCoordinate(item.p3.time);
                const cy = candleSeries.priceToCoordinate(item.p3.price);
                if (ax !== null && ay !== null && bx !== null && by !== null && cx !== null && cy !== null) {
                    const dx = (bx + cx) / 2 - ax;
                    const dy = (by + cy) / 2 - ay;
                    drawSegment(bx, by, cx, cy, "rgba(120, 123, 134, 0.6)", 1, true);
                    strokeRayToEdge(ax, ay, dx, dy, "#26a69a", false);
                    strokeRayToEdge(bx, by, dx, dy, "rgba(38, 166, 154, 0.65)", false);
                    strokeRayToEdge(cx, cy, dx, dy, "rgba(38, 166, 154, 0.65)", false);
                    drawContext.fillStyle = "#26a69a";
                    [[ax, ay], [bx, by], [cx, cy]].forEach(([x, y]) => {
                        drawContext.beginPath();
                        drawContext.arc(x, y, 3, 0, Math.PI * 2);
                        drawContext.fill();
                    });
                }
            } else if (item.type === "regression" && item.p1 && item.p2) {
                // 线性回归通道：按两点圈定的时间范围对收盘价拟合，中线加 ±2σ 通道边。
                const from = Math.min(item.p1.time, item.p2.time);
                const to = Math.max(item.p1.time, item.p2.time);
                const segment = state.bars.filter((bar) => bar.time >= from && bar.time <= to);
                const regression = math.regressionChannel(segment);
                if (regression) {
                    const x1 = timeScale.timeToCoordinate(regression.firstTime);
                    const x2 = timeScale.timeToCoordinate(regression.lastTime);
                    const band = 2 * regression.sigma;
                    drawSegment(x1, candleSeries.priceToCoordinate(regression.startPrice), x2, candleSeries.priceToCoordinate(regression.endPrice), "#4dd0e1", 1.5, false);
                    drawSegment(x1, candleSeries.priceToCoordinate(regression.startPrice + band), x2, candleSeries.priceToCoordinate(regression.endPrice + band), "rgba(77, 208, 225, 0.6)", 1, true);
                    drawSegment(x1, candleSeries.priceToCoordinate(regression.startPrice - band), x2, candleSeries.priceToCoordinate(regression.endPrice - band), "rgba(77, 208, 225, 0.6)", 1, true);
                }
            } else if (item.type === "text" && item.p1 && item.text) {
                const x = timeScale.timeToCoordinate(item.p1.time);
                const y = candleSeries.priceToCoordinate(item.p1.price);
                if (x !== null && y !== null) {
                    drawContext.font = "12px sans-serif";
                    const textWidth = drawContext.measureText(item.text).width;
                    drawContext.fillStyle = "rgba(30, 34, 45, 0.88)";
                    drawContext.beginPath();
                    drawContext.rect(x - 2, y - 18, textWidth + 12, 18);
                    drawContext.fill();
                    drawContext.fillStyle = "#f7b924";
                    drawContext.beginPath();
                    drawContext.arc(x, y, 2.5, 0, Math.PI * 2);
                    drawContext.fill();
                    drawContext.fillStyle = "#ffffff";
                    drawContext.fillText(item.text, x + 4, y - 5);
                }
            } else if (item.type === "arrow" && item.p1 && item.p2) {
                drawArrowCoords(
                    timeScale.timeToCoordinate(item.p1.time),
                    candleSeries.priceToCoordinate(item.p1.price),
                    timeScale.timeToCoordinate(item.p2.time),
                    candleSeries.priceToCoordinate(item.p2.price));
            } else if (item.type === "ellipse" && item.p1 && item.p2) {
                const x1 = timeScale.timeToCoordinate(item.p1.time);
                const y1 = candleSeries.priceToCoordinate(item.p1.price);
                const x2 = timeScale.timeToCoordinate(item.p2.time);
                const y2 = candleSeries.priceToCoordinate(item.p2.price);
                if (x1 !== null && y1 !== null && x2 !== null && y2 !== null) {
                    drawContext.fillStyle = "rgba(110, 168, 254, 0.07)";
                    drawContext.strokeStyle = "#6ea8fe";
                    drawContext.lineWidth = 1.5;
                    drawContext.setLineDash([]);
                    drawContext.beginPath();
                    drawContext.ellipse((x1 + x2) / 2, (y1 + y2) / 2, Math.abs(x2 - x1) / 2, Math.abs(y2 - y1) / 2, 0, 0, Math.PI * 2);
                    drawContext.fill();
                    drawContext.stroke();
                }
            }
        });
        if (measureResult && measureResult.p1 && measureResult.p2) {
            // 测量结果：虚线连接两点，末端信息框给出价差、涨跌幅、K 线根数与时长。
            const x1 = timeScale.timeToCoordinate(measureResult.p1.time);
            const y1 = candleSeries.priceToCoordinate(measureResult.p1.price);
            const x2 = timeScale.timeToCoordinate(measureResult.p2.time);
            const y2 = candleSeries.priceToCoordinate(measureResult.p2.price);
            if (x1 !== null && y1 !== null && x2 !== null && y2 !== null) {
                drawSegment(x1, y1, x2, y2, "rgba(255, 255, 255, 0.85)", 1.5, true);
                const diff = measureResult.p2.price - measureResult.p1.price;
                const pct = measureResult.p1.price ? diff / measureResult.p1.price * 100 : 0;
                const barCount = state.bars.filter((bar) => bar.time >= Math.min(measureResult.p1.time, measureResult.p2.time)
                    && bar.time <= Math.max(measureResult.p1.time, measureResult.p2.time)).length;
                const seconds = Math.abs(measureResult.p2.time - measureResult.p1.time);
                const duration = seconds >= 86400
                    ? `${Math.floor(seconds / 86400)}天${Math.floor(seconds % 86400 / 3600)}小时`
                    : seconds >= 3600
                        ? `${Math.floor(seconds / 3600)}小时${Math.floor(seconds % 3600 / 60)}分`
                        : `${Math.floor(seconds / 60)}分`;
                const lines = [
                    `${diff >= 0 ? "+" : ""}${formatPrice(diff)} (${diff >= 0 ? "+" : ""}${pct.toFixed(2)}%)`,
                    `${barCount} 根K线 · ${duration}`
                ];
                drawContext.font = "11px sans-serif";
                const boxWidth = Math.max(...lines.map((line) => drawContext.measureText(line).width)) + 14;
                const boxX = Math.min(Math.max(x2 + 8, 4), Math.max(4, width - boxWidth - 4));
                const boxY = Math.min(Math.max(y2 - 10, 4), Math.max(4, height - 40));
                drawContext.fillStyle = "rgba(20, 24, 33, 0.9)";
                drawContext.beginPath();
                drawContext.rect(boxX, boxY, boxWidth, 36);
                drawContext.fill();
                drawContext.fillStyle = diff >= 0 ? "#26a69a" : "#ef5350";
                drawContext.fillText(lines[0], boxX + 7, boxY + 15);
                drawContext.fillStyle = "#d1d4dc";
                drawContext.fillText(lines[1], boxX + 7, boxY + 30);
            }
        }
        if (drawPending) {
            const pendingX = timeScale.timeToCoordinate(drawPending.time);
            const pendingY = candleSeries.priceToCoordinate(drawPending.price);
            if (pendingX !== null && pendingY !== null) {
                drawContext.fillStyle = "#f7b924";
                drawContext.beginPath();
                drawContext.arc(pendingX, pendingY, 3.5, 0, Math.PI * 2);
                drawContext.fill();
            }

            if (drawPending2) {
                const pending2X = timeScale.timeToCoordinate(drawPending2.time);
                const pending2Y = candleSeries.priceToCoordinate(drawPending2.price);
                if (pending2X !== null && pending2Y !== null) {
                    drawContext.fillStyle = "#f7b924";
                    drawContext.beginPath();
                    drawContext.arc(pending2X, pending2Y, 3.5, 0, Math.PI * 2);
                    drawContext.fill();
                }
            }

            if (drawPreview && pendingX !== null && pendingY !== null) {
                if (drawTool === "rect" || drawTool === "ellipse") {
                    drawRectCoords(pendingX, pendingY, drawPreview.x, drawPreview.y, true);
                } else if (drawTool === "fib") {
                    const cursorPrice = candleSeries.coordinateToPrice(drawPreview.y);
                    if (cursorPrice !== null) {
                        drawFibCoords(
                            Math.min(pendingX, drawPreview.x),
                            Math.max(pendingX, drawPreview.x),
                            drawPending.price,
                            cursorPrice,
                            true);
                    }
                } else {
                    // 预览线：固定点连到光标的原始像素位置，末端与光标精确重叠，不做时间吸附。
                    drawContext.strokeStyle = "#f7b924";
                    drawContext.lineWidth = 2;
                    drawContext.setLineDash([6, 4]);
                    drawContext.beginPath();
                    drawContext.moveTo(pendingX, pendingY);
                    drawContext.lineTo(drawPreview.x, drawPreview.y);
                    drawContext.stroke();
                    drawContext.setLineDash([]);
                    drawContext.fillStyle = "#f7b924";
                    drawContext.beginPath();
                    drawContext.arc(drawPreview.x, drawPreview.y, 3, 0, Math.PI * 2);
                    drawContext.fill();
                    if (drawTool === "pitchfork" && drawPending2) {
                        // 音叉第三点预览：第二锚点也连一条虚线到光标，前两点之间画淡线。
                        const pending2X = timeScale.timeToCoordinate(drawPending2.time);
                        const pending2Y = candleSeries.priceToCoordinate(drawPending2.price);
                        if (pending2X !== null && pending2Y !== null) {
                            drawSegment(pending2X, pending2Y, drawPreview.x, drawPreview.y, "#f7b924", 2, true);
                            drawSegment(pendingX, pendingY, pending2X, pending2Y, "rgba(247, 185, 36, 0.5)", 1, true);
                        }
                    }

                    if (drawTool === "measure") {
                        // 测量预览：在光标旁实时显示与第一点的价差与涨跌幅。
                        const cursorPrice = candleSeries.coordinateToPrice(drawPreview.y);
                        if (cursorPrice !== null) {
                            const diff = cursorPrice - drawPending.price;
                            const pct = drawPending.price ? diff / drawPending.price * 100 : 0;
                            drawContext.font = "11px sans-serif";
                            drawContext.fillStyle = diff >= 0 ? "#26a69a" : "#ef5350";
                            drawContext.fillText(
                                `${diff >= 0 ? "+" : ""}${formatPrice(diff)} (${diff >= 0 ? "+" : ""}${pct.toFixed(2)}%)`,
                                drawPreview.x + 10,
                                drawPreview.y - 8);
                        }
                    }
                }
            }

        }
    }

    function setDrawTool(tool) {
        drawTool = drawTool === tool ? null : tool;
        drawPending = null;
        drawPending2 = null;
        drawPreview = null;
        measureResult = null;
        container.style.cursor = drawTool ? "crosshair" : "";
        document.querySelectorAll("[data-draw-tool]").forEach((button) => {
            button.classList.toggle("active", button.dataset.drawTool === drawTool);
        });
        applyInteractionOptions();
        redrawDrawings();
    }

    document.querySelectorAll("[data-draw-tool]").forEach((button) => {
        button.addEventListener("click", () => {
            setDrawTool(button.dataset.drawTool);
            document.querySelectorAll(".chart-menu").forEach((item) => {
                item.hidden = true;
            });
        });
    });
    document.querySelectorAll("[data-draw-action]").forEach((button) => {
        button.addEventListener("click", () => {
            if (button.dataset.drawAction === "undo") {
                drawings.pop();
            } else if (button.dataset.drawAction === "clear") {
                drawings = [];
                measureResult = null;
            }

            saveDrawings();
            redrawDrawings();
        });
    });

    container.addEventListener("click", (event) => {
        if (!drawTool || !state.symbol) {
            return;
        }

        const rect = container.getBoundingClientRect();
        const time = chart.timeScale().coordinateToTime(event.clientX - rect.left);
        let price = candleSeries.coordinateToPrice(event.clientY - rect.top);
        if (time === null || time === undefined || price === null) {
            return;
        }

        // 磁吸开启时，落点价格吸附到所在 K 线开/高/低/收中最近的一个。
        if (magnetOn) {
            const bar = state.bars.find((item) => item.time === time);
            if (bar) {
                price = [bar.open, bar.high, bar.low, bar.close]
                    .reduce((best, candidate) => Math.abs(candidate - price) < Math.abs(best - price) ? candidate : best, bar.close);
            }
        }

        if (drawTool === "hline") {
            drawings.push({ type: "hline", price });
            saveDrawings();
            redrawDrawings();
            return;
        }

        if (drawTool === "text") {
            openTextEditor(event.clientX - rect.left, event.clientY - rect.top, { time, price });
            return;
        }

        if (!drawPending) {
            drawPending = { time, price };
            drawPreview = { x: event.clientX - rect.left, y: event.clientY - rect.top };
            redrawDrawings();
            return;
        }

        if (drawTool === "pitchfork" && !drawPending2) {
            drawPending2 = { time, price };
            redrawDrawings();
            return;
        }

        if (drawTool === "measure") {
            // 测量只展示结果，不写入保存的画线集。
            measureResult = { p1: drawPending, p2: { time, price } };
        } else if (drawTool === "pitchfork") {
            drawings.push({ type: "pitchfork", p1: drawPending, p2: drawPending2, p3: { time, price } });
            saveDrawings();
        } else if (drawTool === "channel") {
            const channel = { type: "channel", p1: drawPending, p2: { time, price }, offUp: 0, offDown: 0 };
            computeChannelOffsets(channel);
            drawings.push(channel);
            saveDrawings();
        } else {
            drawings.push({ type: drawTool, p1: drawPending, p2: { time, price } });
            saveDrawings();
        }

        drawPending = null;
        drawPending2 = null;
        drawPreview = null;
        redrawDrawings();
    });

    // 平行通道的宽度：取两点时间范围内各根 K 线相对主线的最大上偏/下偏（价格偏移）。
    function computeChannelOffsets(channel) {
        const from = Math.min(channel.p1.time, channel.p2.time);
        const to = Math.max(channel.p1.time, channel.p2.time);
        if (channel.p2.time === channel.p1.time) {
            return;
        }

        state.bars.forEach((bar) => {
            if (bar.time < from || bar.time > to) {
                return;
            }

            const ratio = (bar.time - channel.p1.time) / (channel.p2.time - channel.p1.time);
            const linePrice = channel.p1.price + (channel.p2.price - channel.p1.price) * ratio;
            channel.offUp = Math.max(channel.offUp, bar.high - linePrice);
            channel.offDown = Math.max(channel.offDown, linePrice - bar.low);
        });
    }

    // 文本标注编辑器：在落点处浮一个输入框，回车/失焦确认，Esc 取消。
    function openTextEditor(x, y, point) {
        const input = document.createElement("input");
        input.type = "text";
        input.className = "chart-text-editor";
        input.placeholder = "输入标注，回车确认";
        input.style.left = `${x}px`;
        input.style.top = `${Math.max(0, y - 22)}px`;
        container.appendChild(input);
        input.focus();
        let settled = false;
        const settle = (save) => {
            if (settled) {
                return;
            }

            settled = true;
            const text = input.value.trim();
            input.remove();
            if (save && text) {
                drawings.push({ type: "text", p1: point, text });
                saveDrawings();
            }

            redrawDrawings();
        };
        input.addEventListener("keydown", (event) => {
            event.stopPropagation();
            if (event.key === "Enter") {
                settle(true);
            } else if (event.key === "Escape") {
                settle(false);
            }
        });
        input.addEventListener("blur", () => settle(true));
        input.addEventListener("click", (event) => event.stopPropagation());
    }

    // 预览追踪（单一数据源）：直接采用图表十字光标自身上报的坐标画预览末端，
    // 末端与十字线交点同源同点、必然重叠；不做时间/价格换算，避免吸附偏移。
    // （探针实测：该坐标与浏览器指针事件换算的坐标完全一致。）
    chart.subscribeCrosshairMove((param) => {
        if (!drawPending || !param || !param.point) {
            return;
        }

        drawPreview = { x: param.point.x, y: param.point.y };
        redrawDrawings();
    });

    document.addEventListener("keydown", (event) => {
        if (event.key === "Escape" && drawTool) {
            setDrawTool(null);
        }
    });

    // 磁吸开关（左工具栏）：状态记在 localStorage 里。
    const magnetButton = document.getElementById("chartMagnetBtn");
    let magnetOn = false;
    try {
        magnetOn = window.localStorage.getItem("openorders.chartMagnet") === "1";
    } catch (error) {
        magnetOn = false;
    }

    function applyMagnet() {
        magnetButton?.classList.toggle("active", magnetOn);
        magnetButton?.setAttribute("aria-pressed", magnetOn ? "true" : "false");
    }

    magnetButton?.addEventListener("click", () => {
        magnetOn = !magnetOn;
        try {
            window.localStorage.setItem("openorders.chartMagnet", magnetOn ? "1" : "0");
        } catch (error) {
        }

        applyMagnet();
    });
    applyMagnet();

    if (window.ResizeObserver) {
        new ResizeObserver(() => redrawDrawings()).observe(container);
    }

    loadDrawings();

    // 尾根刷新循环：一次应答回来立即发下一次请求，不断循环，节奏由往返耗时自然决定；
    // 整表加载中、页面不可见或暂无品种时短暂等待，请求失败时退避 1 秒避免空转。
    async function tailLoop() {
        for (; ;) {
            if (!state.symbol || state.loading || document.hidden) {
                await delay(300);
                continue;
            }

            const succeeded = await refreshTail();
            if (!succeeded) {
                await delay(1000);
            }
        }
    }

    tailLoop();
})();
