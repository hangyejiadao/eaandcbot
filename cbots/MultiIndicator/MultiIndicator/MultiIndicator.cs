using System;
using System.Collections.Generic;
using cAlgo.API;
using cAlgo.API.Indicators;
using cAlgo.API.Internals;

namespace cAlgo
{
    [Indicator(IsOverlay = true, TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
    public class MultiIndicator : Indicator
    {
        private const string ModeClosedBarOnly = "ClosedBarOnly";
        private const string ModeLiveBar = "LiveBar";
        private const double HeaderRowHeight = 82;
        private const double DataRowHeight = 70;
        private const double CellPadding = 1;
        private const double TableMargin = 8;
        private const double DashboardFontSize = 21;
        private const double DashboardTextHeight = DashboardFontSize + 10;
        private const string DashboardFontFamily = "Microsoft YaHei UI";
        private static readonly Color HeaderBackgroundColor = Color.FromArgb(255, 34, 34, 34);
        private static readonly Color CellBackgroundColor = Color.FromArgb(235, 0, 0, 0);

        [Parameter("Calculation Mode", DefaultValue = ModeClosedBarOnly, Group = "Display")]
        public string CalculationMode { get; set; }

        [Parameter("Show Indicator Details", DefaultValue = true, Group = "Display")]
        public bool ShowIndicatorDetails { get; set; }

        [Parameter("Show Source Time", DefaultValue = true, Group = "Display")]
        public bool ShowSourceTime { get; set; }

        [Parameter("Table Border Color", DefaultValue = "White", Group = "Display")]
        public Color TableBorderColor { get; set; }

        [Parameter("Time Frame Strong Score", DefaultValue = 4, MinValue = 1, Group = "Scoring")]
        public int TimeFrameStrongScore { get; set; }

        [Parameter("Global Strong Score", DefaultValue = 12, MinValue = 1, Group = "Scoring")]
        public int GlobalStrongScore { get; set; }

        [Parameter("Use Time Frame 1", DefaultValue = true, Group = "Time Frames")]
        public bool UseTimeFrame1 { get; set; }

        [Parameter("Time Frame 1", DefaultValue = "Minute5", Group = "Time Frames")]
        public TimeFrame TimeFrame1 { get; set; }

        [Parameter("Time Frame 1 Weight", DefaultValue = 1, MinValue = 1, Group = "Time Frames")]
        public int TimeFrame1Weight { get; set; }

        [Parameter("Use Time Frame 2", DefaultValue = true, Group = "Time Frames")]
        public bool UseTimeFrame2 { get; set; }

        [Parameter("Time Frame 2", DefaultValue = "Minute15", Group = "Time Frames")]
        public TimeFrame TimeFrame2 { get; set; }

        [Parameter("Time Frame 2 Weight", DefaultValue = 1, MinValue = 1, Group = "Time Frames")]
        public int TimeFrame2Weight { get; set; }

        [Parameter("Use Time Frame 3", DefaultValue = true, Group = "Time Frames")]
        public bool UseTimeFrame3 { get; set; }

        [Parameter("Time Frame 3", DefaultValue = "Hour", Group = "Time Frames")]
        public TimeFrame TimeFrame3 { get; set; }

        [Parameter("Time Frame 3 Weight", DefaultValue = 2, MinValue = 1, Group = "Time Frames")]
        public int TimeFrame3Weight { get; set; }

        [Parameter("Use Time Frame 4", DefaultValue = true, Group = "Time Frames")]
        public bool UseTimeFrame4 { get; set; }

        [Parameter("Time Frame 4", DefaultValue = "Hour4", Group = "Time Frames")]
        public TimeFrame TimeFrame4 { get; set; }

        [Parameter("Time Frame 4 Weight", DefaultValue = 3, MinValue = 1, Group = "Time Frames")]
        public int TimeFrame4Weight { get; set; }

        [Parameter("Use Time Frame 5", DefaultValue = false, Group = "Time Frames")]
        public bool UseTimeFrame5 { get; set; }

        [Parameter("Time Frame 5", DefaultValue = "Daily", Group = "Time Frames")]
        public TimeFrame TimeFrame5 { get; set; }

        [Parameter("Time Frame 5 Weight", DefaultValue = 4, MinValue = 1, Group = "Time Frames")]
        public int TimeFrame5Weight { get; set; }

        [Parameter("Use MA Trend", DefaultValue = true, Group = "MA Trend")]
        public bool UseMaTrend { get; set; }

        [Parameter("MA Type", DefaultValue = MovingAverageType.Exponential, Group = "MA Trend")]
        public MovingAverageType MaType { get; set; }

        [Parameter("MA Fast Period", DefaultValue = 20, MinValue = 2, Group = "MA Trend")]
        public int MaFastPeriod { get; set; }

        [Parameter("MA Slow Period", DefaultValue = 50, MinValue = 3, Group = "MA Trend")]
        public int MaSlowPeriod { get; set; }

        [Parameter("MA Weight", DefaultValue = 2, MinValue = 1, Group = "MA Trend")]
        public int MaTrendWeight { get; set; }

        [Parameter("MA Neutral Ticks", DefaultValue = 2, MinValue = 0, Group = "MA Trend")]
        public int MaNeutralTicks { get; set; }

        [Parameter("Use MACD", DefaultValue = true, Group = "MACD")]
        public bool UseMacd { get; set; }

        [Parameter("MACD Long Cycle", DefaultValue = 26, MinValue = 2, Group = "MACD")]
        public int MacdLongCycle { get; set; }

        [Parameter("MACD Short Cycle", DefaultValue = 12, MinValue = 2, Group = "MACD")]
        public int MacdShortCycle { get; set; }

        [Parameter("MACD Signal Period", DefaultValue = 9, MinValue = 1, Group = "MACD")]
        public int MacdSignalPeriod { get; set; }

        [Parameter("MACD Weight", DefaultValue = 2, MinValue = 1, Group = "MACD")]
        public int MacdWeight { get; set; }

        [Parameter("MACD Neutral Ticks", DefaultValue = 1, MinValue = 0, Group = "MACD")]
        public int MacdNeutralTicks { get; set; }

        [Parameter("Use RSI", DefaultValue = true, Group = "RSI")]
        public bool UseRsi { get; set; }

        [Parameter("RSI Period", DefaultValue = 14, MinValue = 2, Group = "RSI")]
        public int RsiPeriod { get; set; }

        [Parameter("RSI Bull Level", DefaultValue = 55, MinValue = 1, MaxValue = 99, Group = "RSI")]
        public double RsiBullLevel { get; set; }

        [Parameter("RSI Bear Level", DefaultValue = 45, MinValue = 1, MaxValue = 99, Group = "RSI")]
        public double RsiBearLevel { get; set; }

        [Parameter("RSI Weight", DefaultValue = 1, MinValue = 1, Group = "RSI")]
        public int RsiWeight { get; set; }

        [Parameter("Use ADX Filter", DefaultValue = true, Group = "ADX Filter")]
        public bool UseAdxFilter { get; set; }

        [Parameter("ADX Period", DefaultValue = 14, MinValue = 2, Group = "ADX Filter")]
        public int AdxPeriod { get; set; }

        [Parameter("ADX Min Value", DefaultValue = 20, MinValue = 1, Group = "ADX Filter")]
        public double AdxMinValue { get; set; }

        [Parameter("ADX MA Type", DefaultValue = MovingAverageType.Simple, Group = "ADX Filter")]
        public MovingAverageType AdxMaType { get; set; }

        private readonly List<TimeFrameContext> _contexts = new List<TimeFrameContext>();
        private ApplicationDraggable _dashboardDraggable;
        private StackPanel _dashboardPanel;
        private StackPanel _dashboardContent;
        private Button _toggleButton;
        private TextBlock _titleText;
        private TextBlock _metaText;
        private Grid _tableGrid;
        private TextBlock _footerText;
        private TextBlock[,] _tableCells;
        private Border[,] _tableBorders;
        private DashboardColumn[] _dashboardColumns;
        private bool _isPanelCollapsed;
        private bool _isValid;
        private bool _closedBarOnly;
        private string _validationMessage;

        protected override void Initialize()
        {
            _contexts.Clear();
            _isValid = ValidateParameters(out _validationMessage);
            _closedBarOnly = !IsLiveMode();

            if (!_isValid)
            {
                CreateDashboardPanel(0);
                Print("MultiIndicator disabled: {0}", _validationMessage);
                UpdateDashboard(DashboardReport.SafeState(SymbolName, _validationMessage));
                return;
            }

            AddContextIfEnabled(UseTimeFrame1, TimeFrame1, TimeFrame1Weight);
            AddContextIfEnabled(UseTimeFrame2, TimeFrame2, TimeFrame2Weight);
            AddContextIfEnabled(UseTimeFrame3, TimeFrame3, TimeFrame3Weight);
            AddContextIfEnabled(UseTimeFrame4, TimeFrame4, TimeFrame4Weight);
            AddContextIfEnabled(UseTimeFrame5, TimeFrame5, TimeFrame5Weight);
            CreateDashboardPanel(_contexts.Count);
        }

        public override void Calculate(int index)
        {
            if (!IsLastBar)
                return;

            if (!_isValid)
            {
                UpdateDashboard(DashboardReport.SafeState(SymbolName, _validationMessage));
                return;
            }

            if (index < 0 || Bars.Count == 0)
                return;

            var sourceTime = Bars.OpenTimes[index];
            var report = BuildReport(sourceTime);
            UpdateDashboard(report);
        }

        private void CreateDashboardPanel(int dataRowCount)
        {
            _dashboardColumns = CreateDashboardColumns();

            _toggleButton = new Button
            {
                Text = "隐藏",
                Width = 64,
                Height = 34,
                Margin = 6,
                BackgroundColor = HeaderBackgroundColor,
                ForegroundColor = Color.White,
                FontWeight = FontWeight.ExtraBold
            };
            _toggleButton.Click += args => ToggleDashboardPanel();

            _titleText = new TextBlock
            {
                Text = "MultiIndicator " + SymbolName,
                ForegroundColor = Color.White,
                FontWeight = FontWeight.ExtraBold,
                FontFamily = DashboardFontFamily,
                FontSize = DashboardFontSize,
                Margin = 6,
                VerticalAlignment = VerticalAlignment.Center
            };

            _metaText = new TextBlock
            {
                Text = "Waiting for chart data...",
                ForegroundColor = Color.White,
                FontFamily = DashboardFontFamily,
                FontSize = DashboardFontSize,
                Margin = 6
            };

            _tableGrid = new Grid(dataRowCount + 1, _dashboardColumns.Length)
            {
                Margin = TableMargin,
                BackgroundColor = TableBorderColor,
                ShowGridLines = true
            };

            ApplyTableLayout(dataRowCount);

            _tableCells = new TextBlock[dataRowCount + 1, _dashboardColumns.Length];
            _tableBorders = new Border[dataRowCount + 1, _dashboardColumns.Length];

            for (var columnIndex = 0; columnIndex < _dashboardColumns.Length; columnIndex++)
            {
                var headerCell = CreateTableCell(_dashboardColumns[columnIndex], _dashboardColumns[columnIndex].Header, Color.White, FontWeight.ExtraBold);
                _tableCells[0, columnIndex] = headerCell;
                _tableGrid.AddChild(CreateTableBorder(headerCell, 0, columnIndex), 0, columnIndex);
            }

            for (var rowIndex = 1; rowIndex <= dataRowCount; rowIndex++)
            {
                for (var columnIndex = 0; columnIndex < _dashboardColumns.Length; columnIndex++)
                {
                    var cell = CreateTableCell(_dashboardColumns[columnIndex], string.Empty, Color.White, FontWeight.ExtraBold);
                    _tableCells[rowIndex, columnIndex] = cell;
                    _tableGrid.AddChild(CreateTableBorder(cell, rowIndex, columnIndex), rowIndex, columnIndex);
                }
            }

            _footerText = new TextBlock
            {
                Text = "仅显示指标状态，不执行交易。",
                ForegroundColor = Color.White,
                FontFamily = DashboardFontFamily,
                FontSize = DashboardFontSize,
                Margin = 6
            };

            _dashboardPanel = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                BackgroundColor = Color.Black,
                Opacity = 0.92,
                Width = CalculatePanelWidth(),
                Margin = 8
            };

            var headerPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                BackgroundColor = HeaderBackgroundColor
            };
            headerPanel.AddChild(_toggleButton);
            headerPanel.AddChild(_titleText);

            _dashboardContent = new StackPanel
            {
                Orientation = Orientation.Vertical
            };
            _dashboardContent.AddChild(_metaText);
            _dashboardContent.AddChild(_tableGrid);
            _dashboardContent.AddChild(_footerText);

            _dashboardPanel.AddChild(headerPanel);
            _dashboardPanel.AddChild(_dashboardContent);

            _dashboardDraggable = Application.Draggables.Add();
            _dashboardDraggable.ShowGrip = true;
            _dashboardDraggable.Child = _dashboardPanel;
        }

        private void ToggleDashboardPanel()
        {
            _isPanelCollapsed = !_isPanelCollapsed;

            if (_dashboardContent != null)
                _dashboardContent.IsVisible = !_isPanelCollapsed;

            if (_toggleButton != null)
                _toggleButton.Text = _isPanelCollapsed ? "显示" : "隐藏";

            if (_dashboardPanel != null)
                _dashboardPanel.Width = _isPanelCollapsed ? 84 : CalculatePanelWidth();
        }

        private void ApplyTableLayout(int dataRowCount)
        {
            for (var columnIndex = 0; columnIndex < _dashboardColumns.Length; columnIndex++)
                _tableGrid.Columns[columnIndex].SetWidthInPixels(_dashboardColumns[columnIndex].Width);

            _tableGrid.Rows[0].SetHeightInPixels(HeaderRowHeight);

            for (var rowIndex = 1; rowIndex <= dataRowCount; rowIndex++)
                _tableGrid.Rows[rowIndex].SetHeightInPixels(DataRowHeight);
        }

        private double CalculatePanelWidth()
        {
            var width = TableMargin * 2 + 12;

            foreach (var column in _dashboardColumns)
                width += column.Width;

            return width;
        }

        private DashboardColumn[] CreateDashboardColumns()
        {
            var columns = new List<DashboardColumn>
            {
                new DashboardColumn("周期", 72, TextAlignment.Center, row => row.TimeFrame, row => row.TimeFrameColor),
                new DashboardColumn("MA", 78, TextAlignment.Center, row => row.Ma, row => row.MaColor),
                new DashboardColumn("MACD", 78, TextAlignment.Center, row => row.Macd, row => row.MacdColor),
                new DashboardColumn("RSI", 70, TextAlignment.Center, row => row.Rsi, row => row.RsiColor),
                new DashboardColumn("ADX", 70, TextAlignment.Center, row => row.Adx, row => row.AdxColor),
                new DashboardColumn("分数", 80, TextAlignment.Center, row => row.Score, row => row.ScoreColor),
                new DashboardColumn("方向", 112, TextAlignment.Center, row => row.Bias, row => row.BiasColor),
                new DashboardColumn("冲突", 86, TextAlignment.Center, row => row.Conflict, row => row.ConflictColor)
            };

            if (ShowSourceTime)
                columns.Add(new DashboardColumn("时间", 72, TextAlignment.Center, row => row.SourceTime, row => row.TimeFrameColor));

            if (ShowIndicatorDetails)
                columns.Add(new DashboardColumn("计数", 200, TextAlignment.Left, row => row.Counts, row => row.TimeFrameColor));

            return columns.ToArray();
        }

        private TextBlock CreateTableCell(DashboardColumn column, string text, Color color, FontWeight fontWeight)
        {
            return new TextBlock
            {
                Text = text,
                ForegroundColor = color,
                FontWeight = fontWeight,
                Width = Math.Max(10, column.Width - CellPadding * 2),
                Height = DashboardTextHeight,
                Margin = 0,
                TextAlignment = column.Alignment,
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                FontFamily = DashboardFontFamily,
                FontSize = DashboardFontSize,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private Border CreateTableBorder(TextBlock child, int row, int column)
        {
            var border = new Border
            {
                Child = child,
                BorderColor = TableBorderColor,
                BorderThickness = 1,
                BackgroundColor = row == 0 ? HeaderBackgroundColor : CellBackgroundColor,
                Padding = CellPadding,
                CornerRadius = 0,
                Width = _dashboardColumns[column].Width,
                Height = row == 0 ? HeaderRowHeight : DataRowHeight,
                Margin = 0
            };

            _tableBorders[row, column] = border;
            return border;
        }

        private void UpdateDashboard(DashboardReport report)
        {
            if (_titleText == null || report == null)
                return;

            _titleText.Text = report.Title;
            _titleText.ForegroundColor = Color.White;

            _metaText.Text = report.Meta;
            _metaText.ForegroundColor = Color.White;

            _footerText.Text = report.Footer;
            _footerText.ForegroundColor = report.Color;
            UpdateTableBorderColors();

            if (_tableCells == null || _dashboardColumns == null)
                return;

            for (var rowIndex = 0; rowIndex < _contexts.Count; rowIndex++)
            {
                var row = rowIndex < report.Rows.Count ? report.Rows[rowIndex] : DashboardRow.Empty();
                var tableRowIndex = rowIndex + 1;

                for (var columnIndex = 0; columnIndex < _dashboardColumns.Length; columnIndex++)
                {
                    var column = _dashboardColumns[columnIndex];
                    var cell = _tableCells[tableRowIndex, columnIndex];

                    cell.Text = column.GetText(row);
                    cell.ForegroundColor = column.GetColor(row);
                }
            }
        }

        private void UpdateTableBorderColors()
        {
            if (_tableBorders == null)
                return;

            if (_tableGrid != null)
                _tableGrid.BackgroundColor = TableBorderColor;

            for (var rowIndex = 0; rowIndex < _tableBorders.GetLength(0); rowIndex++)
            {
                for (var columnIndex = 0; columnIndex < _tableBorders.GetLength(1); columnIndex++)
                {
                    var border = _tableBorders[rowIndex, columnIndex];
                    if (border != null)
                        border.BorderColor = TableBorderColor;
                }
            }
        }

        private DashboardReport BuildReport(DateTime sourceTime)
        {
            var rows = new List<DashboardRow>();
            var globalScore = 0;

            foreach (var context in _contexts)
            {
                var frameSignal = EvaluateTimeFrame(context, sourceTime);
                rows.Add(frameSignal.ToDashboardRow());
                globalScore += frameSignal.Score * context.Weight;
            }

            var globalDirection = MapScoreToDirection(globalScore, GlobalStrongScore);

            return new DashboardReport
            {
                Title = "MultiIndicator  " + SymbolName,
                Meta = "Chart TF: " + Bars.TimeFrame + "  Mode: " + CurrentModeName() + "  Anchor: " + sourceTime.ToString("yyyy-MM-dd HH:mm") + " UTC",
                Rows = rows,
                Footer = "全局: " + DirectionText(globalDirection) + "  分数 " + FormatScore(globalScore) + "  |  仅显示，不执行交易。",
                Color = DirectionColor(globalDirection)
            };
        }

        private TimeFrameSignal EvaluateTimeFrame(TimeFrameContext context, DateTime sourceTime)
        {
            var barIndex = FindAlignedBarIndex(context.Bars, sourceTime, _closedBarOnly);
            if (barIndex < 0)
                return TimeFrameSignal.NoData(context, "No closed aligned bar");

            var sourceBarTime = context.Bars.OpenTimes[barIndex];
            var signals = new List<IndicatorSignal>();

            if (UseMaTrend)
                signals.Add(EvaluateMaTrend(context, barIndex, sourceBarTime));

            if (UseMacd)
                signals.Add(EvaluateMacd(context, barIndex, sourceBarTime));

            if (UseRsi)
                signals.Add(EvaluateRsi(context, barIndex, sourceBarTime));

            IndicatorSignal adxSignal = null;
            var filterPassed = true;

            if (UseAdxFilter)
            {
                adxSignal = EvaluateAdx(context, barIndex, sourceBarTime);
                signals.Add(adxSignal);
                filterPassed = adxSignal.HasData && adxSignal.FilterPassed;
            }

            var rawScore = 0;
            var bullCount = 0;
            var bearCount = 0;
            var neutralCount = 0;

            foreach (var signal in signals)
            {
                if (!signal.IsDirectional)
                    continue;

                rawScore += signal.WeightedScore;

                if ((int)signal.Direction > 0)
                    bullCount++;
                else if ((int)signal.Direction < 0)
                    bearCount++;
                else
                    neutralCount++;
            }

            var score = filterPassed ? rawScore : 0;
            var direction = MapScoreToDirection(score, TimeFrameStrongScore);

            return new TimeFrameSignal
            {
                Context = context,
                Signals = signals,
                RawScore = rawScore,
                Score = score,
                Direction = direction,
                BullCount = bullCount,
                BearCount = bearCount,
                NeutralCount = neutralCount,
                IsConflict = bullCount > 0 && bearCount > 0,
                IsFiltered = UseAdxFilter && !filterPassed,
                SourceBarTime = sourceBarTime
            };
        }

        private IndicatorSignal EvaluateMaTrend(TimeFrameContext context, int barIndex, DateTime sourceBarTime)
        {
            if (!HasEnoughBars(context.Bars, barIndex, MaSlowPeriod + 2))
                return IndicatorSignal.NoData("MA", MaTrendWeight, true, sourceBarTime, "Not enough bars");

            var fast = context.FastMa.Result[barIndex];
            var slow = context.SlowMa.Result[barIndex];
            var previousFast = context.FastMa.Result[barIndex - 1];
            var close = context.Bars.ClosePrices[barIndex];
            var tolerance = Symbol.TickSize * MaNeutralTicks;

            if (HasInvalidValue(fast, slow, previousFast, close))
                return IndicatorSignal.NoData("MA", MaTrendWeight, true, sourceBarTime, "Invalid MA value");

            if (Math.Abs(fast - slow) <= tolerance)
                return IndicatorSignal.Create("MA", SignalDirection.Neutral, MaTrendWeight, true, sourceBarTime, "Fast and slow MA are near");

            if (fast > slow && close > fast && fast > previousFast)
                return IndicatorSignal.Create("MA", SignalDirection.StrongBull, MaTrendWeight, true, sourceBarTime, "Fast>Slow, Close>Fast, Fast rising");

            if (fast > slow && close > slow)
                return IndicatorSignal.Create("MA", SignalDirection.Bull, MaTrendWeight, true, sourceBarTime, "Fast>Slow and Close>Slow");

            if (fast < slow && close < fast && fast < previousFast)
                return IndicatorSignal.Create("MA", SignalDirection.StrongBear, MaTrendWeight, true, sourceBarTime, "Fast<Slow, Close<Fast, Fast falling");

            if (fast < slow && close < slow)
                return IndicatorSignal.Create("MA", SignalDirection.Bear, MaTrendWeight, true, sourceBarTime, "Fast<Slow and Close<Slow");

            return IndicatorSignal.Create("MA", SignalDirection.Neutral, MaTrendWeight, true, sourceBarTime, "Price is between trend lines");
        }

        private IndicatorSignal EvaluateMacd(TimeFrameContext context, int barIndex, DateTime sourceBarTime)
        {
            var minBars = Math.Max(MacdLongCycle, MacdShortCycle) + MacdSignalPeriod + 2;
            if (!HasEnoughBars(context.Bars, barIndex, minBars))
                return IndicatorSignal.NoData("MACD", MacdWeight, true, sourceBarTime, "Not enough bars");

            var macd = context.Macd.MACD[barIndex];
            var signal = context.Macd.Signal[barIndex];
            var histogram = context.Macd.Histogram[barIndex];
            var previousHistogram = context.Macd.Histogram[barIndex - 1];
            var tolerance = Symbol.TickSize * MacdNeutralTicks;

            if (HasInvalidValue(macd, signal, histogram, previousHistogram))
                return IndicatorSignal.NoData("MACD", MacdWeight, true, sourceBarTime, "Invalid MACD value");

            if (Math.Abs(histogram) <= tolerance)
                return IndicatorSignal.Create("MACD", SignalDirection.Neutral, MacdWeight, true, sourceBarTime, "Histogram near zero");

            if (macd > signal && histogram > 0 && histogram > previousHistogram)
                return IndicatorSignal.Create("MACD", SignalDirection.StrongBull, MacdWeight, true, sourceBarTime, "MACD>Signal and histogram rising");

            if (macd > signal && histogram > 0)
                return IndicatorSignal.Create("MACD", SignalDirection.Bull, MacdWeight, true, sourceBarTime, "MACD>Signal and histogram>0");

            if (macd < signal && histogram < 0 && histogram < previousHistogram)
                return IndicatorSignal.Create("MACD", SignalDirection.StrongBear, MacdWeight, true, sourceBarTime, "MACD<Signal and histogram falling");

            if (macd < signal && histogram < 0)
                return IndicatorSignal.Create("MACD", SignalDirection.Bear, MacdWeight, true, sourceBarTime, "MACD<Signal and histogram<0");

            return IndicatorSignal.Create("MACD", SignalDirection.Neutral, MacdWeight, true, sourceBarTime, "MACD components conflict");
        }

        private IndicatorSignal EvaluateRsi(TimeFrameContext context, int barIndex, DateTime sourceBarTime)
        {
            if (!HasEnoughBars(context.Bars, barIndex, RsiPeriod + 2))
                return IndicatorSignal.NoData("RSI", RsiWeight, true, sourceBarTime, "Not enough bars");

            var rsi = context.Rsi.Result[barIndex];
            if (double.IsNaN(rsi))
                return IndicatorSignal.NoData("RSI", RsiWeight, true, sourceBarTime, "Invalid RSI value");

            if (rsi > RsiBullLevel)
                return IndicatorSignal.Create("RSI", SignalDirection.Bull, RsiWeight, true, sourceBarTime, "RSI>" + RsiBullLevel.ToString("0.##"));

            if (rsi < RsiBearLevel)
                return IndicatorSignal.Create("RSI", SignalDirection.Bear, RsiWeight, true, sourceBarTime, "RSI<" + RsiBearLevel.ToString("0.##"));

            return IndicatorSignal.Create("RSI", SignalDirection.Neutral, RsiWeight, true, sourceBarTime, "RSI neutral zone");
        }

        private IndicatorSignal EvaluateAdx(TimeFrameContext context, int barIndex, DateTime sourceBarTime)
        {
            if (!HasEnoughBars(context.Bars, barIndex, AdxPeriod + 2))
                return IndicatorSignal.NoData("ADX", 0, false, sourceBarTime, "Not enough bars");

            var adx = context.Dms.ADX[barIndex];
            if (double.IsNaN(adx))
                return IndicatorSignal.NoData("ADX", 0, false, sourceBarTime, "Invalid ADX value");

            if (adx >= AdxMinValue)
                return IndicatorSignal.Filter("ADX", true, sourceBarTime, "OK " + adx.ToString("0.##"));

            return IndicatorSignal.Filter("ADX", false, sourceBarTime, "Weak " + adx.ToString("0.##"));
        }

        private void AddContextIfEnabled(bool enabled, TimeFrame timeFrame, int weight)
        {
            if (!enabled)
                return;

            var bars = MarketData.GetBars(timeFrame);
            var context = new TimeFrameContext
            {
                TimeFrame = timeFrame,
                Name = FormatTimeFrameName(timeFrame),
                Weight = weight,
                Bars = bars
            };

            if (UseMaTrend)
            {
                context.FastMa = Indicators.MovingAverage(bars.ClosePrices, MaFastPeriod, MaType);
                context.SlowMa = Indicators.MovingAverage(bars.ClosePrices, MaSlowPeriod, MaType);
            }

            if (UseMacd)
                context.Macd = Indicators.MacdCrossOver(bars.ClosePrices, MacdLongCycle, MacdShortCycle, MacdSignalPeriod);

            if (UseRsi)
                context.Rsi = Indicators.RelativeStrengthIndex(bars.ClosePrices, RsiPeriod);

            if (UseAdxFilter)
                context.Dms = Indicators.DirectionalMovementSystem(bars, AdxPeriod, AdxMaType);

            _contexts.Add(context);
        }

        private int FindAlignedBarIndex(Bars targetBars, DateTime sourceTime, bool closedOnly)
        {
            if (targetBars == null || targetBars.Count == 0)
                return -1;

            var low = 0;
            var high = targetBars.Count - 1;
            var result = -1;

            while (low <= high)
            {
                var middle = low + (high - low) / 2;
                var openTime = targetBars.OpenTimes[middle];

                if (openTime <= sourceTime)
                {
                    result = middle;
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }

            if (result < 0)
                return -1;

            if (!closedOnly)
                return result;

            var nextIndex = result + 1;
            if (nextIndex < targetBars.Count && targetBars.OpenTimes[nextIndex] <= sourceTime)
                return result;

            return result - 1;
        }

        private bool ValidateParameters(out string message)
        {
            if (!UseTimeFrame1 && !UseTimeFrame2 && !UseTimeFrame3 && !UseTimeFrame4 && !UseTimeFrame5)
            {
                message = "Enable at least one time frame.";
                return false;
            }

            if (!UseMaTrend && !UseMacd && !UseRsi)
            {
                message = "Enable at least one directional indicator: MA, MACD, or RSI.";
                return false;
            }

            if (UseMaTrend && MaFastPeriod >= MaSlowPeriod)
            {
                message = "MA Fast Period must be lower than MA Slow Period.";
                return false;
            }

            if (UseMacd && MacdShortCycle >= MacdLongCycle)
            {
                message = "MACD Short Cycle must be lower than MACD Long Cycle.";
                return false;
            }

            if (UseRsi && RsiBullLevel <= RsiBearLevel)
            {
                message = "RSI Bull Level must be greater than RSI Bear Level.";
                return false;
            }

            if (UseTimeFrame1 && TimeFrame1Weight <= 0 || UseTimeFrame2 && TimeFrame2Weight <= 0 ||
                UseTimeFrame3 && TimeFrame3Weight <= 0 || UseTimeFrame4 && TimeFrame4Weight <= 0 ||
                UseTimeFrame5 && TimeFrame5Weight <= 0)
            {
                message = "Enabled time frame weights must be greater than zero.";
                return false;
            }

            if (UseMaTrend && MaTrendWeight <= 0 || UseMacd && MacdWeight <= 0 || UseRsi && RsiWeight <= 0)
            {
                message = "Enabled indicator weights must be greater than zero.";
                return false;
            }

            if (!IsClosedMode() && !IsLiveMode())
                Print("Unknown Calculation Mode '{0}', fallback to ClosedBarOnly.", CalculationMode);

            message = string.Empty;
            return true;
        }

        private bool IsClosedMode()
        {
            return string.Equals(CalculationMode, ModeClosedBarOnly, StringComparison.OrdinalIgnoreCase);
        }

        private bool IsLiveMode()
        {
            return string.Equals(CalculationMode, ModeLiveBar, StringComparison.OrdinalIgnoreCase);
        }

        private string CurrentModeName()
        {
            return _closedBarOnly ? ModeClosedBarOnly : ModeLiveBar;
        }

        private static bool HasEnoughBars(Bars bars, int barIndex, int requiredBars)
        {
            return bars != null && barIndex >= Math.Max(1, requiredBars - 1) && barIndex < bars.Count;
        }

        private static bool HasInvalidValue(params double[] values)
        {
            foreach (var value in values)
            {
                if (double.IsNaN(value) || double.IsInfinity(value))
                    return true;
            }

            return false;
        }

        private static SignalDirection MapScoreToDirection(int score, int strongScore)
        {
            if (score >= strongScore)
                return SignalDirection.StrongBull;

            if (score > 0)
                return SignalDirection.Bull;

            if (score <= -strongScore)
                return SignalDirection.StrongBear;

            if (score < 0)
                return SignalDirection.Bear;

            return SignalDirection.Neutral;
        }

        private static string DirectionText(SignalDirection direction)
        {
            switch (direction)
            {
                case SignalDirection.StrongBull:
                    return "强牛";
                case SignalDirection.Bull:
                    return "牛";
                case SignalDirection.Bear:
                    return "熊";
                case SignalDirection.StrongBear:
                    return "强熊";
                default:
                    return "中性";
            }
        }

        private static string CompactDirectionText(SignalDirection direction)
        {
            switch (direction)
            {
                case SignalDirection.StrongBull:
                    return "强牛";
                case SignalDirection.Bull:
                    return "牛";
                case SignalDirection.Bear:
                    return "熊";
                case SignalDirection.StrongBear:
                    return "强熊";
                default:
                    return "中性";
            }
        }

        private static string FormatScore(int score)
        {
            return score > 0 ? "+" + score : score.ToString();
        }

        private static string FormatTimeFrameName(TimeFrame timeFrame)
        {
            var name = timeFrame.ToString();

            if (name.StartsWith("Minute", StringComparison.Ordinal))
                return "M" + name.Substring("Minute".Length);

            if (name == "Hour")
                return "H1";

            if (name.StartsWith("Hour", StringComparison.Ordinal))
                return "H" + name.Substring("Hour".Length);

            if (name == "Daily")
                return "D1";

            if (name == "Weekly")
                return "W1";

            if (name == "Monthly")
                return "MN1";

            return name;
        }

        private static Color DirectionColor(SignalDirection direction)
        {
            switch (direction)
            {
                case SignalDirection.StrongBull:
                case SignalDirection.Bull:
                    return Color.Green;
                case SignalDirection.StrongBear:
                case SignalDirection.Bear:
                    return Color.Red;
                default:
                    return Color.White;
            }
        }

        private sealed class DashboardColumn
        {
            private readonly Func<DashboardRow, string> _textSelector;
            private readonly Func<DashboardRow, Color> _colorSelector;

            public DashboardColumn(string header, double width, TextAlignment alignment, Func<DashboardRow, string> textSelector, Func<DashboardRow, Color> colorSelector)
            {
                Header = header;
                Width = width;
                Alignment = alignment;
                _textSelector = textSelector;
                _colorSelector = colorSelector;
            }

            public string Header { get; private set; }
            public double Width { get; private set; }
            public TextAlignment Alignment { get; private set; }

            public string GetText(DashboardRow row)
            {
                return _textSelector(row);
            }

            public Color GetColor(DashboardRow row)
            {
                return _colorSelector(row);
            }
        }

        private sealed class DashboardRow
        {
            public string TimeFrame { get; set; }
            public string Ma { get; set; }
            public string Macd { get; set; }
            public string Rsi { get; set; }
            public string Adx { get; set; }
            public string Score { get; set; }
            public string Bias { get; set; }
            public string Conflict { get; set; }
            public string SourceTime { get; set; }
            public string Counts { get; set; }
            public Color TimeFrameColor { get; set; }
            public Color MaColor { get; set; }
            public Color MacdColor { get; set; }
            public Color RsiColor { get; set; }
            public Color AdxColor { get; set; }
            public Color ScoreColor { get; set; }
            public Color BiasColor { get; set; }
            public Color ConflictColor { get; set; }

            public static DashboardRow Empty()
            {
                return new DashboardRow
                {
                    TimeFrame = string.Empty,
                    Ma = string.Empty,
                    Macd = string.Empty,
                    Rsi = string.Empty,
                    Adx = string.Empty,
                    Score = string.Empty,
                    Bias = string.Empty,
                    Conflict = string.Empty,
                    SourceTime = string.Empty,
                    Counts = string.Empty,
                    TimeFrameColor = Color.White,
                    MaColor = Color.White,
                    MacdColor = Color.White,
                    RsiColor = Color.White,
                    AdxColor = Color.White,
                    ScoreColor = Color.White,
                    BiasColor = Color.White,
                    ConflictColor = Color.White
                };
            }
        }

        private sealed class DashboardReport
        {
            public string Title { get; set; }
            public string Meta { get; set; }
            public List<DashboardRow> Rows { get; set; }
            public string Footer { get; set; }
            public Color Color { get; set; }

            public static DashboardReport SafeState(string symbolName, string message)
            {
                return new DashboardReport
                {
                    Title = "MultiIndicator  " + symbolName,
                    Meta = "Safe state: " + message,
                    Rows = new List<DashboardRow>(),
                    Footer = "请修正参数并重新加载指标。",
                    Color = Color.Red
                };
            }
        }

        private sealed class TimeFrameContext
        {
            public string Name { get; set; }
            public TimeFrame TimeFrame { get; set; }
            public int Weight { get; set; }
            public Bars Bars { get; set; }
            public MovingAverage FastMa { get; set; }
            public MovingAverage SlowMa { get; set; }
            public MacdCrossOver Macd { get; set; }
            public RelativeStrengthIndex Rsi { get; set; }
            public DirectionalMovementSystem Dms { get; set; }
        }

        private sealed class TimeFrameSignal
        {
            public TimeFrameContext Context { get; set; }
            public List<IndicatorSignal> Signals { get; set; }
            public int RawScore { get; set; }
            public int Score { get; set; }
            public SignalDirection Direction { get; set; }
            public int BullCount { get; set; }
            public int BearCount { get; set; }
            public int NeutralCount { get; set; }
            public bool IsConflict { get; set; }
            public bool IsFiltered { get; set; }
            public DateTime SourceBarTime { get; set; }
            public string NoDataReason { get; set; }

            public static TimeFrameSignal NoData(TimeFrameContext context, string reason)
            {
                return new TimeFrameSignal
                {
                    Context = context,
                    Signals = new List<IndicatorSignal>(),
                    Direction = SignalDirection.Neutral,
                    RawScore = 0,
                    Score = 0,
                    SourceBarTime = DateTime.MinValue,
                    NoDataReason = reason
                };
            }

            public string ToDisplayLine(bool showDetails, bool showSourceTime)
            {
                if (!string.IsNullOrEmpty(NoDataReason))
                    return Pad(Context.Name, 8) + " 无数据   无数据   无数据   无数据   +0          中性      " + NoDataReason;

                var ma = FindSignalText("MA");
                var macd = FindSignalText("MACD");
                var rsi = FindSignalText("RSI");
                var adx = FindSignalText("ADX");
                var conflict = IsConflict ? "是" : "否";
                var score = FormatScore(Score);

                if (IsFiltered)
                    score = score + " raw " + FormatScore(RawScore);

                var line = Pad(Context.Name, 8) +
                           Pad(ma, 9) +
                           Pad(macd, 9) +
                           Pad(rsi, 9) +
                           Pad(adx, 9) +
                           Pad(score, 12) +
                           Pad(DirectionText(Direction), 14) +
                           conflict;

                if (showSourceTime)
                    line += "  " + SourceBarTime.ToString("HH:mm");

                if (showDetails)
                    line += "  牛:" + BullCount + " 中:" + NeutralCount + " 熊:" + BearCount;

                return line;
            }

            public DashboardRow ToDashboardRow()
            {
                if (!string.IsNullOrEmpty(NoDataReason))
                {
                    return new DashboardRow
                    {
                        TimeFrame = Context.Name,
                        Ma = "无数据",
                        Macd = "无数据",
                        Rsi = "无数据",
                        Adx = "无数据",
                        Score = "+0",
                        Bias = DirectionText(SignalDirection.Neutral),
                        Conflict = "无数据",
                        SourceTime = "--",
                        Counts = "无数据",
                        TimeFrameColor = Color.White,
                        MaColor = Color.Gray,
                        MacdColor = Color.Gray,
                        RsiColor = Color.Gray,
                        AdxColor = Color.Gray,
                        ScoreColor = Color.Gray,
                        BiasColor = Color.Gray,
                        ConflictColor = Color.Gray
                    };
                }

                var score = FormatScore(Score);
                if (IsFiltered)
                    score = score + " raw " + FormatScore(RawScore);

                return new DashboardRow
                {
                    TimeFrame = Context.Name,
                    Ma = FindSignalText("MA"),
                    Macd = FindSignalText("MACD"),
                    Rsi = FindSignalText("RSI"),
                    Adx = FindSignalText("ADX"),
                    Score = score,
                    Bias = DirectionText(Direction),
                    Conflict = IsConflict ? "是" : "否",
                    SourceTime = SourceBarTime.ToString("HH:mm"),
                    Counts = "牛:" + BullCount + " 中:" + NeutralCount + " 熊:" + BearCount,
                    TimeFrameColor = Color.White,
                    MaColor = FindSignalColor("MA"),
                    MacdColor = FindSignalColor("MACD"),
                    RsiColor = FindSignalColor("RSI"),
                    AdxColor = FindSignalColor("ADX"),
                    ScoreColor = DirectionColor(Direction),
                    BiasColor = DirectionColor(Direction),
                    ConflictColor = IsConflict ? Color.Yellow : Color.White
                };
            }

            private string FindSignalText(string name)
            {
                foreach (var signal in Signals)
                {
                    if (signal.Name == name)
                        return signal.DisplayText;
                }

                return "关闭";
            }

            private Color FindSignalColor(string name)
            {
                foreach (var signal in Signals)
                {
                    if (signal.Name == name)
                        return SignalColor(signal);
                }

                return Color.Gray;
            }

            private static Color SignalColor(IndicatorSignal signal)
            {
                if (signal == null || !signal.HasData)
                    return Color.Gray;

                if (!signal.IsDirectional)
                    return signal.FilterPassed ? Color.Green : Color.Red;

                return DirectionColor(signal.Direction);
            }

            private static string Pad(string value, int width)
            {
                if (value == null)
                    value = string.Empty;

                if (value.Length >= width)
                    return value.Substring(0, width - 1) + " ";

                return value.PadRight(width);
            }
        }

        private sealed class IndicatorSignal
        {
            public string Name { get; set; }
            public SignalDirection Direction { get; set; }
            public int RawScore { get; set; }
            public int Weight { get; set; }
            public int WeightedScore { get; set; }
            public bool HasData { get; set; }
            public bool IsDirectional { get; set; }
            public bool FilterPassed { get; set; }
            public string Reason { get; set; }
            public DateTime SourceBarTime { get; set; }

            public string DisplayText
            {
                get
                {
                    if (!HasData)
                        return "无数据";

                    if (!IsDirectional)
                        return FilterPassed ? "OK" : "弱";

                    return CompactDirectionText(Direction);
                }
            }

            public static IndicatorSignal Create(string name, SignalDirection direction, int weight, bool isDirectional, DateTime sourceBarTime, string reason)
            {
                var rawScore = isDirectional ? (int)direction : 0;
                return new IndicatorSignal
                {
                    Name = name,
                    Direction = direction,
                    RawScore = rawScore,
                    Weight = weight,
                    WeightedScore = rawScore * weight,
                    HasData = true,
                    IsDirectional = isDirectional,
                    FilterPassed = true,
                    SourceBarTime = sourceBarTime,
                    Reason = reason
                };
            }

            public static IndicatorSignal Filter(string name, bool filterPassed, DateTime sourceBarTime, string reason)
            {
                return new IndicatorSignal
                {
                    Name = name,
                    Direction = SignalDirection.Neutral,
                    RawScore = 0,
                    Weight = 0,
                    WeightedScore = 0,
                    HasData = true,
                    IsDirectional = false,
                    FilterPassed = filterPassed,
                    SourceBarTime = sourceBarTime,
                    Reason = reason
                };
            }

            public static IndicatorSignal NoData(string name, int weight, bool isDirectional, DateTime sourceBarTime, string reason)
            {
                return new IndicatorSignal
                {
                    Name = name,
                    Direction = SignalDirection.Neutral,
                    RawScore = 0,
                    Weight = weight,
                    WeightedScore = 0,
                    HasData = false,
                    IsDirectional = isDirectional,
                    FilterPassed = false,
                    SourceBarTime = sourceBarTime,
                    Reason = reason
                };
            }
        }
    }

    public enum SignalDirection
    {
        StrongBear = -2,
        Bear = -1,
        Neutral = 0,
        Bull = 1,
        StrongBull = 2
    }
}
