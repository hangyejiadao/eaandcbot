using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using cAlgo.API;
using BreakoutOnnxBot;
using BreakoutOnnxBot.Onnx;

namespace cAlgo.Robots
{
    /// <summary>
    /// 突破模式枚举：实体突破（模型契约冻结）/ 收盘突破（实验）。
    /// </summary>
    public enum BreakoutMode
    {
        /// <summary>实体突破（契约默认）。</summary>
        EntityBreak = 0,

        /// <summary>收盘突破（实验用，特征语义与训练模型不一致）。</summary>
        CloseBreak = 1,
    }

    /// <summary>
    /// 手数模式枚举：固定手数 / 账户风险百分比。
    /// </summary>
    public enum BreakoutVolumeMode
    {
        /// <summary>固定手数（units）。</summary>
        Fixed = 0,

        /// <summary>账户风险百分比（按止损距离反推手数）。</summary>
        RiskPercent = 1,
    }

    /// <summary>
    /// AI 突破 EA：N 周期动态高低点突破 + ONNX 真假突破过滤（设计文档 §5/§10-§12）。
    /// 四层过滤：EMA 方向 -> ADX>=25 -> 实体+ATR 突破结构 -> AI 概率>=阈值。
    /// 只操作本 Label 仓位；每笔订单必带止损；禁止马丁/网格/加仓/双向持仓。
    /// 默认已收盘K线信号（OnBarClosed）；OnTick 仅处理必须实时的移动止损。
    /// AccessRights=FullAccess：用于加载 OnnxRuntime 原生组件与模型/标量文件，
    /// 原因、风险与替代方案见项目 README（仓库 AGENTS.md 提权说明要求）。
    /// </summary>
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
    public class BreakoutOnnxBot : Robot
    {
        /// <summary>策略唯一 Label：只识别和管理本 Label 订单与仓位，不干扰其他策略与人工单。</summary>
        private const string StrategyLabel = "BreakoutOnnxBot";

        /// <summary>漂移监控窗口：最近 N 笔已平仓交易。</summary>
        private const int DriftWindowSize = 50;

        // ---- 参数（中文显示名 + 中文分组，构建门禁强制要求） ----

        /// <summary>通道回溯K线数：突破基准由最近 N 根已收盘K线高低点构成。</summary>
        [Parameter("突破回溯K线数", DefaultValue = 20, MinValue = 10, MaxValue = 100, Step = 1, Group = "突破结构")]
        public int BreakoutLookback { get; set; }

        /// <summary>突破模式：实体突破（契约默认）/ 收盘突破（实验）。</summary>
        [Parameter("突破模式", DefaultValue = BreakoutMode.EntityBreak, Group = "突破结构")]
        public BreakoutMode BreakoutMode { get; set; }

        /// <summary>最小突破幅度（ATR 倍数，过滤影线刺破毛刺）。</summary>
        [Parameter("最小ATR突破幅度", DefaultValue = 0.20, MinValue = 0.00, MaxValue = 1.00, Step = 0.05, Group = "突破结构")]
        public double MinBreakoutAtr { get; set; }

        /// <summary>趋势过滤 EMA 周期（模型契约按 EMA50 冻结，改动仅影响规则层并给出警告）。</summary>
        [Parameter("EMA周期", DefaultValue = 50, MinValue = 10, MaxValue = 200, Step = 1, Group = "趋势")]
        public int EmaPeriod { get; set; }

        /// <summary>趋势过滤 ADX 周期（模型契约按 ADX14 冻结，改动仅影响规则层并给出警告）。</summary>
        [Parameter("ADX周期", DefaultValue = 14, MinValue = 10, MaxValue = 50, Step = 1, Group = "趋势")]
        public int AdxPeriod { get; set; }

        /// <summary>ADX 趋势门槛：低于该值视为震荡行情，屏蔽全部突破信号。</summary>
        [Parameter("ADX趋势门槛", DefaultValue = 25.0, MinValue = 15.0, MaxValue = 40.0, Step = 1.0, Group = "趋势")]
        public double AdxMinTrend { get; set; }

        /// <summary>AI 概率阈值：模型输出有效突破概率达到该值才允许开仓。</summary>
        [Parameter("概率阈值", DefaultValue = 0.65, MinValue = 0.50, MaxValue = 0.95, Step = 0.01, Group = "AI模型")]
        public double AiProbThreshold { get; set; }

        /// <summary>亚洲时段概率上浮：低流动性时段在阈值上额外加码，弱化信号。</summary>
        [Parameter("亚洲时段概率上浮", DefaultValue = 0.05, MinValue = 0.00, MaxValue = 0.20, Step = 0.01, Group = "AI模型")]
        public double AsiaProbBoost { get; set; }

        /// <summary>亚洲时段开始小时（服务器 UTC 时间，含）。</summary>
        [Parameter("亚洲时段开始", DefaultValue = 0, MinValue = 0, MaxValue = 23, Step = 1, Group = "AI模型")]
        public int AsiaStartHour { get; set; }

        /// <summary>亚洲时段结束小时（服务器 UTC 时间，不含）。</summary>
        [Parameter("亚洲时段结束", DefaultValue = 7, MinValue = 0, MaxValue = 23, Step = 1, Group = "AI模型")]
        public int AsiaEndHour { get; set; }

        /// <summary>ATR 止损倍数：SL = 入场价 ∓ ATR14×倍数。</summary>
        [Parameter("ATR止损倍数", DefaultValue = 1.5, MinValue = 1.0, MaxValue = 2.5, Step = 0.1, Group = "出场")]
        public double AtrStopMultiplier { get; set; }

        /// <summary>盈亏比：TP 距离 = SL 距离 × 盈亏比。</summary>
        [Parameter("盈亏比", DefaultValue = 2.0, MinValue = 1.0, MaxValue = 5.0, Step = 0.1, Group = "出场")]
        public double RewardRiskRatio { get; set; }

        /// <summary>移动止损开关：盈利达标后自动锁利。</summary>
        [Parameter("移动止损开关", DefaultValue = false, Group = "出场")]
        public bool UseTrailingStop { get; set; }

        /// <summary>移动止损触发阈值：盈利（ATR 倍数）达到该值后启动。</summary>
        [Parameter("移动止损触发ATR", DefaultValue = 1.0, MinValue = 0.5, MaxValue = 3.0, Step = 0.1, Group = "出场")]
        public double TrailTriggerAtr { get; set; }

        /// <summary>移动止损步长：距现价回撤步长（ATR 倍数）。</summary>
        [Parameter("移动止损步长ATR", DefaultValue = 0.5, MinValue = 0.1, MaxValue = 2.0, Step = 0.1, Group = "出场")]
        public double TrailStepAtr { get; set; }

        /// <summary>反向AI突破平仓开关：出现反向高概率突破立即离场。</summary>
        [Parameter("反向AI突破平仓", DefaultValue = true, Group = "出场")]
        public bool UseReverseAiExit { get; set; }

        /// <summary>反向平仓概率阈值：反向突破概率达到该值才平仓。</summary>
        [Parameter("反向平仓概率阈值", DefaultValue = 0.65, MinValue = 0.50, MaxValue = 0.95, Step = 0.01, Group = "出场")]
        public double ReverseProbThreshold { get; set; }

        /// <summary>超时平仓：持仓超过该K线数无利润强制退出（0=关闭）。</summary>
        [Parameter("超时平仓K线数", DefaultValue = 0, MinValue = 0, MaxValue = 500, Step = 1, Group = "出场")]
        public int MaxHoldBars { get; set; }

        /// <summary>手数模式：固定手数 / 账户风险百分比。</summary>
        [Parameter("手数模式", DefaultValue = BreakoutVolumeMode.Fixed, Group = "资金")]
        public BreakoutVolumeMode VolumeMode { get; set; }

        /// <summary>固定手数（Symbol 单位，units）。</summary>
        [Parameter("固定手数", DefaultValue = 1000.0, MinValue = 1.0, Group = "资金")]
        public double FixedVolume { get; set; }

        /// <summary>单笔风险百分比：按止损距离反推手数（仅风险百分比模式）。</summary>
        [Parameter("风险百分比", DefaultValue = 1.0, MinValue = 0.1, MaxValue = 5.0, Step = 0.1, Group = "资金")]
        public double RiskPercent { get; set; }

        /// <summary>单日最大亏损：相对当日起始权益的最大回撤百分比，触发后当日禁仓。</summary>
        [Parameter("单日最大亏损%", DefaultValue = 3.0, MinValue = 0.5, MaxValue = 10.0, Step = 0.5, Group = "资金风控")]
        public double MaxDailyLossPercent { get; set; }

        /// <summary>单日最大开仓次数：触发后当日禁仓。</summary>
        [Parameter("单日最大开仓次数", DefaultValue = 5, MinValue = 1, MaxValue = 50, Step = 1, Group = "资金风控")]
        public int MaxDailyTrades { get; set; }

        /// <summary>最大点差：超限放弃订单，防止滑点扩大。</summary>
        [Parameter("最大点差(pips)", DefaultValue = 2.5, MinValue = 0.1, MaxValue = 20.0, Step = 0.1, Group = "订单")]
        public double MaxSpreadPips { get; set; }

        /// <summary>交易时段开始小时（服务器 UTC 时间，含；支持跨零点）。</summary>
        [Parameter("交易时段开始", DefaultValue = 8, MinValue = 0, MaxValue = 23, Step = 1, Group = "时间")]
        public int TradingStartHour { get; set; }

        /// <summary>交易时段结束小时（服务器 UTC 时间，不含；支持跨零点）。</summary>
        [Parameter("交易时段结束", DefaultValue = 22, MinValue = 0, MaxValue = 23, Step = 1, Group = "时间")]
        public int TradingEndHour { get; set; }

        /// <summary>周五休市前禁新单提前小时数（0=关闭）。</summary>
        [Parameter("周五禁新单提前小时", DefaultValue = 4, MinValue = 0, MaxValue = 48, Step = 1, Group = "时间")]
        public int FridayCloseHours { get; set; }

        /// <summary>ONNX 模型路径（cBot Files 相对路径或绝对路径）。</summary>
        [Parameter("ONNX模型路径", DefaultValue = "model.onnx", Group = "资源")]
        public string ModelPath { get; set; }

        /// <summary>标准化参数路径（scaler.json，cBot Files 相对路径或绝对路径）。</summary>
        [Parameter("标准化参数路径", DefaultValue = "scaler.json", Group = "资源")]
        public string ScalerPath { get; set; }

        /// <summary>漂移告警胜率阈值：滚动胜率低于该值打印重训告警（仅告警不改模型）。</summary>
        [Parameter("漂移告警胜率阈值", DefaultValue = 0.35, MinValue = 0.0, MaxValue = 1.0, Step = 0.05, Group = "漂移监控")]
        public double DriftWinRateThreshold { get; set; }

        /// <summary>漂移监控最少笔数：样本不足不触发告警。</summary>
        [Parameter("漂移监控最少笔数", DefaultValue = 20, MinValue = 5, MaxValue = 200, Step = 1, Group = "漂移监控")]
        public int MinDriftTrades { get; set; }

        // ---- 运行状态 ----

        private BreakoutEngine _engine;
        private ScalerContract _scaler;
        private ModelInference _model;
        private DateTime _lastProcessedTime = DateTime.MinValue;
        private int _entryBarIndex = -1;
        private string _currentDay = string.Empty;
        private int _tradesToday;
        private double _dayStartEquity;
        private readonly List<bool> _driftOutcomes = new List<bool>();

        /// <summary>
        /// 启动：参数校验、加载 scaler/ONNX、预热引擎、挂接平仓事件。任一环节失败立即 Stop。
        /// </summary>
        protected override void OnStart()
        {
            Print("BreakoutOnnxBot 启动：品种=" + SymbolName + " 周期=" + TimeFrame);

            // 参数合法性检查（设计文档 §12：OnStart 必须校验并拒绝非法参数）
            if (TradingStartHour == TradingEndHour)
            {
                Print("交易时段开始与结束小时相同，参数无效，停止。");
                Stop();
                return;
            }

            if (BreakoutLookback != BreakoutEngine.BreakoutLookback)
            {
                Print("警告：模型基于 N=" + BreakoutEngine.BreakoutLookback + " 训练，当前 N=" + BreakoutLookback + "，特征语义与模型不一致。");
            }

            if (EmaPeriod != BreakoutEngine.EmaSlow || AdxPeriod != BreakoutEngine.AdxPeriod)
            {
                Print("警告：模型特征契约按 EMA50/ADX14 冻结，当前参数仅影响规则过滤层。");
            }

            if (BreakoutMode != BreakoutMode.EntityBreak)
            {
                Print("警告：模型基于实体突破训练，切换收盘突破会改变特征语义，仅供实验。");
            }

            if (TimeFrame != TimeFrame.Hour)
            {
                Print("警告：模型契约为 H1，当前图表周期非 H1，特征口径与训练不一致。");
            }

            // 加载标准化契约（特征顺序校验失败即停止）
            try
            {
                // 注意：cAlgo.API 也有 File 类型，必须用全限定名避免歧义
                _scaler = ScalerContract.Parse(System.IO.File.ReadAllText(ScalerPath));
                if (_scaler == null || !_scaler.ValidateOrder(FeatureContract.Names))
                {
                    Print("scaler.json 特征顺序与冻结契约不一致，停止。");
                    Stop();
                    return;
                }
            }
            catch (Exception ex)
            {
                Print("scaler.json 加载失败：" + ex.Message + "，停止。");
                Stop();
                return;
            }

            // 加载 ONNX 模型（单例；失败即停止，绝不允许带病运行）
            _model = new ModelInference();
            try
            {
                _model.Load(ModelPath, FeatureContract.Count);
            }
            catch (Exception ex)
            {
                Print("ONNX 模型加载失败：" + ex.Message + "，停止。");
                Stop();
                return;
            }

            // 引擎预热：用图表内全部已收盘K线喂入（历史越全与训练端越一致）
            _engine = new BreakoutEngine(
                EmaPeriod,
                AdxPeriod,
                AdxMinTrend,
                BreakoutMode == BreakoutMode.EntityBreak,
                BreakoutLookback);

            int closedCount = Bars.Count > 1 ? Bars.Count - 1 : 0;
            for (int i = 0; i < closedCount; i++)
            {
                var b = Bars[i];
                _engine.FeedBar(b.OpenTime, b.Open, b.High, b.Low, b.Close);
            }

            if (closedCount > 0)
            {
                _lastProcessedTime = Bars[closedCount - 1].OpenTime;
            }

            _dayStartEquity = Account.Equity;
            _currentDay = Server.Time.Date.ToString("yyyy-MM-dd");
            Positions.Closed += Positions_Closed;

            Print("预热完成：已收盘K线=" + closedCount + "，模型已加载，等待突破信号。");
        }

        /// <summary>
        /// 已收盘K线主信号：喂入刚收盘的K线，评估突破、过滤、推理与下单。
        /// </summary>
        protected override void OnBarClosed()
        {
            int index = Bars.Count - 2; // 刚收盘的K线（最后一个为未收盘K线）
            if (index < 0)
            {
                return;
            }

            var bar = Bars[index];
            if (bar.OpenTime <= _lastProcessedTime)
            {
                return; // 防重入：预热已处理过
            }

            _lastProcessedTime = bar.OpenTime;
            _engine.FeedBar(bar.OpenTime, bar.Open, bar.High, bar.Low, bar.Close);
            HandleClosedBar();
        }

        /// <summary>
        /// Tick 事件：只处理必须实时的移动止损（信号一律在已收盘K线上）。
        /// </summary>
        protected override void OnTick()
        {
            if (UseTrailingStop)
            {
                TryTrailingStop();
            }
        }

        /// <summary>
        /// 停止：释放 ONNX 会话，防止退出时泄漏。
        /// </summary>
        protected override void OnStop()
        {
            Positions.Closed -= Positions_Closed;
            if (_model != null)
            {
                _model.Dispose();
            }

            Print("BreakoutOnnxBot 已停止。");
        }

        /// <summary>
        /// 运行时错误：记录完整错误码与消息，不允许静默忽略。
        /// </summary>
        /// <param name="error">cTrader 传入的错误对象。</param>
        protected override void OnError(Error error)
        {
            // Error 类型只有 Code 与 TradeResult（无 Message），打印可用的全部信息
            Print("运行时错误：Code=" + error.Code
                + " TradeResult=" + (error.TradeResult == null ? "无" : error.TradeResult.Error.ToString()));
        }

        /// <summary>
        /// 每根已收盘K线的完整处理：事件评估 -> 持仓管理 -> 风控预检 -> 过滤 -> 推理 -> 下单。
        /// </summary>
        private void HandleClosedBar()
        {
            var evt = _engine.EvaluateLastBar(); // 每根K线只评估一次（冷却期内置）

            ManagePositions(evt);

            if (!PassPreTradeChecks())
            {
                return;
            }

            if (evt == null || !evt.PassesTrendFilter)
            {
                return;
            }

            if (!TryEvaluateSignal(evt, out double prob))
            {
                Print(evt.Time.ToString("yyyy-MM-dd HH:mm") + " 特征异常（NaN/Inf），跳过推理。");
                return;
            }

            double threshold = AiProbThreshold + (IsAsiaSession(Server.Time) ? AsiaProbBoost : 0.0);
            Print("突破信号：" + (evt.Direction == 1 ? "上破" : "下破")
                + " 概率=" + prob.ToString("F4") + " 阈值=" + threshold.ToString("F2"));

            if (prob < threshold)
            {
                return;
            }

            ExecuteEntry(evt.Direction, prob);
        }

        /// <summary>
        /// 持仓管理：超时平仓与反向AI突破平仓（均检查 TradeResult）。
        /// </summary>
        /// <param name="evt">本根K线的突破事件（可能为 null）。</param>
        private void ManagePositions(BreakoutEvent evt)
        {
            var position = Positions.FirstOrDefault(p => p.Label == StrategyLabel && p.SymbolName == SymbolName);
            if (position == null)
            {
                _entryBarIndex = -1;
                return;
            }

            // 超时平仓：持仓超过 MaxHoldBars 根已收盘K线强制退出
            if (MaxHoldBars > 0 && _entryBarIndex >= 0)
            {
                int held = _engine.BarCount - 1 - _entryBarIndex;
                if (held >= MaxHoldBars)
                {
                    CloseWithCheck(position, "超时平仓");
                    return;
                }
            }

            // 反向AI突破平仓：反向突破事件且概率达标即离场
            if (UseReverseAiExit && evt != null)
            {
                bool opposite = (position.TradeType == TradeType.Buy && evt.Direction == -1)
                    || (position.TradeType == TradeType.Sell && evt.Direction == 1);
                if (opposite && TryEvaluateSignal(evt, out double prob) && prob >= ReverseProbThreshold)
                {
                    CloseWithCheck(position, "反向AI突破平仓 prob=" + prob.ToString("F3"));
                }
            }
        }

        /// <summary>
        /// 风控预检：时段、周五禁单、日亏损、日次数、点差、持仓数。
        /// </summary>
        /// <returns>全部通过返回 true。</returns>
        private bool PassPreTradeChecks()
        {
            RollDayIfNeeded();

            var position = Positions.FirstOrDefault(p => p.Label == StrategyLabel && p.SymbolName == SymbolName);
            if (position != null)
            {
                return false; // 禁止同向加仓与双向持仓
            }

            int hour = Server.Time.Hour;
            if (!RiskManager.IsWithinSession(hour, TradingStartHour, TradingEndHour))
            {
                return false;
            }

            if (FridayCloseHours > 0
                && BreakoutEngine.HoursToFridayClose(Server.Time) <= FridayCloseHours)
            {
                return false;
            }

            if (_tradesToday >= MaxDailyTrades)
            {
                return false;
            }

            double dailyLossLimit = _dayStartEquity * MaxDailyLossPercent / 100.0;
            if (_dayStartEquity - Account.Equity >= dailyLossLimit)
            {
                return false;
            }

            if (!RiskManager.IsSpreadWithinLimit(Ask, Bid, Symbols.GetSymbolInfo(SymbolName).PipSize, MaxSpreadPips))
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// 特征计算 + NaN 防护 + 标准化 + ONNX 推理（任一环节异常返回 false，绝不下单）。
        /// </summary>
        /// <param name="evt">突破事件。</param>
        /// <param name="prob">输出：有效突破概率。</param>
        /// <returns>推理成功返回 true。</returns>
        private bool TryEvaluateSignal(BreakoutEvent evt, out double prob)
        {
            prob = 0.0;
            double[] raw = _engine.ComputeFeatures(evt);
            for (int i = 0; i < raw.Length; i++)
            {
                if (!BreakoutEngine.IsFinite(raw[i]))
                {
                    return false; // NaN/Inf 防护：跳过推理，不允许以 0 填充掩盖异常
                }
            }

            double[] std = _scaler.Standardize(FeatureContract.Names, raw);
            for (int i = 0; i < std.Length; i++)
            {
                if (!BreakoutEngine.IsFinite(std[i]))
                {
                    return false;
                }
            }

            prob = _model.Predict(std);
            return true;
        }

        /// <summary>
        /// 执行开仓：止损必设（ATR 倍数）、盈亏比止盈、手数合法化、最大滑点、TradeResult 检查。
        /// </summary>
        /// <param name="direction">突破方向（+1 买 / -1 卖）。</param>
        /// <param name="prob">有效突破概率（写入订单注释便于复盘）。</param>
        private void ExecuteEntry(int direction, double prob)
        {
            var tradeType = direction == 1 ? TradeType.Buy : TradeType.Sell;
            // 公开类型 SymbolInfo（cTrader.Automate 编译期 API 无公开 Symbol 类型）
            var symbol = Symbols.GetSymbolInfo(SymbolName);
            double atr = _engine.Atr14;
            if (!BreakoutEngine.IsFinite(atr) || atr <= 0)
            {
                Print("ATR 无效，放弃开仓。");
                return;
            }

            double slPips = atr * AtrStopMultiplier / symbol.PipSize;
            double tpPips = slPips * RewardRiskRatio;

            double volume;
            if (VolumeMode == BreakoutVolumeMode.RiskPercent)
            {
                double riskAmount = Account.Equity * RiskPercent / 100.0;
                volume = RiskManager.ComputeRiskVolume(riskAmount, slPips, symbol.PipValue);
            }
            else
            {
                volume = FixedVolume;
            }

            volume = RiskManager.NormalizeVolume(symbol, volume);
            if (volume < symbol.VolumeInUnitsMin)
            {
                Print("手数不足品种最小交易量，放弃开仓。");
                return;
            }

            // basePrice：市价参考价（买用 Ask、卖用 Bid），最大滑点由 marketRangePips 控制
            double basePrice = tradeType == TradeType.Buy ? Ask : Bid;
            var result = ExecuteMarketRangeOrder(
                tradeType,
                SymbolName,
                volume,
                MaxSpreadPips,
                basePrice,
                StrategyLabel,
                slPips,
                tpPips,
                "AI突破 prob=" + prob.ToString("F3"));

            if (result.IsSuccessful)
            {
                _tradesToday++;
                _entryBarIndex = _engine.BarCount - 1;
                Print("开仓成功：" + tradeType + " 手数=" + volume.ToString("F0")
                    + " SL=" + slPips.ToString("F1") + "pips TP=" + tpPips.ToString("F1") + "pips");
            }
            else
            {
                Print("开仓失败：" + result.Error);
            }
        }

        /// <summary>
        /// 移动止损：盈利达标后按 ATR 步长锁利（只在改善时修改，检查 TradeResult）。
        /// </summary>
        private void TryTrailingStop()
        {
            var position = Positions.FirstOrDefault(p => p.Label == StrategyLabel && p.SymbolName == SymbolName);
            if (position == null)
            {
                return;
            }

            double atr = _engine.Atr14;
            if (!BreakoutEngine.IsFinite(atr) || atr <= 0)
            {
                return;
            }

            var symbol = Symbols.GetSymbolInfo(SymbolName); // 公开类型 SymbolInfo
            double triggerPips = TrailTriggerAtr * atr / symbol.PipSize;
            if (position.Pips < triggerPips)
            {
                return;
            }

            double stepPips = TrailStepAtr * atr / symbol.PipSize;
            double price = position.TradeType == TradeType.Buy ? Bid : Ask;
            double newStop = position.TradeType == TradeType.Buy
                ? price - stepPips * symbol.PipSize
                : price + stepPips * symbol.PipSize;

            // 只在止损改善时修改（不放松既有止损）
            if (position.StopLoss.HasValue)
            {
                if (position.TradeType == TradeType.Buy && newStop <= position.StopLoss.Value)
                {
                    return;
                }

                if (position.TradeType == TradeType.Sell && newStop >= position.StopLoss.Value)
                {
                    return;
                }
            }

            var result = ModifyPosition(position, newStop, position.TakeProfit);
            if (!result.IsSuccessful)
            {
                Print("移动止损失败：" + result.Error);
            }
        }

        /// <summary>
        /// 平仓并检查结果（超时平仓 / 反向AI平仓共用）。
        /// </summary>
        /// <param name="position">目标仓位。</param>
        /// <param name="reason">平仓原因（写入日志）。</param>
        private void CloseWithCheck(Position position, string reason)
        {
            var result = ClosePosition(position);
            if (result.IsSuccessful)
            {
                Print("平仓成功（" + reason + "）。");
            }
            else
            {
                Print("平仓失败（" + reason + "）：" + result.Error);
            }
        }

        /// <summary>
        /// 仓位关闭事件：只统计本 Label 仓位，用于漂移监控（滚动胜率告警）。
        /// </summary>
        /// <param name="args">cTrader 仓位关闭事件参数。</param>
        private void Positions_Closed(PositionClosedEventArgs args)
        {
            if (args.Position.Label != StrategyLabel)
            {
                return;
            }

            _driftOutcomes.Add(args.Position.NetProfit > 0);
            if (_driftOutcomes.Count > DriftWindowSize)
            {
                _driftOutcomes.RemoveAt(0);
            }

            if (_driftOutcomes.Count >= MinDriftTrades)
            {
                double winRate = _driftOutcomes.Count(b => b) / (double)_driftOutcomes.Count;
                Print("漂移监控：近 " + _driftOutcomes.Count + " 笔胜率 " + winRate.ToString("P1"));
                if (winRate < DriftWinRateThreshold)
                {
                    Print("【漂移告警】滚动胜率低于阈值 " + DriftWinRateThreshold.ToString("P0")
                        + "，建议按设计文档 1~2 个月周期重训模型。");
                }
            }
        }

        /// <summary>
        /// 日期切换：重置当日开仓次数与起始权益基准。
        /// </summary>
        private void RollDayIfNeeded()
        {
            string day = Server.Time.Date.ToString("yyyy-MM-dd");
            if (day != _currentDay)
            {
                _currentDay = day;
                _tradesToday = 0;
                _dayStartEquity = Account.Equity;
            }
        }

        /// <summary>
        /// 判断服务器时间是否处于亚洲低流动性时段（阈值上浮，弱化信号）。
        /// </summary>
        /// <param name="time">服务器时间。</param>
        /// <returns>在亚洲时段返回 true。</returns>
        private bool IsAsiaSession(DateTime time)
        {
            return RiskManager.IsWithinSession(time.Hour, AsiaStartHour, AsiaEndHour);
        }
    }
}
