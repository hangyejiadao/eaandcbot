using System;
using System.Collections.Generic;
using cAlgo.API;

namespace cAlgo
{
    [Indicator(IsOverlay = true, TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class MultiTimeCandles : Indicator
    {
        private const string ModeClosedBarOnly = "ClosedBarOnly";
        private const string ModeLiveBar = "LiveBar";
        private const string DisplayM5 = "5M";
        private const string DisplayM30 = "30M";
        private const string DisplayH1 = "1H";
        private const string DisplayH4 = "4H";
        private const string DisplayD1 = "1D";
        private const int MaxAllowedCandles = 300;
        private const int MaxHistoryLoadPasses = 6;
        private const double LegendFontSize = 14;
        private const double PlotLeftMargin = 72;
        private const double PlotTopMargin = 12;
        private const double PlotRightMargin = 12;
        private const double PlotBottomMargin = 48;

        [Parameter("Calculation Mode", DefaultValue = ModeClosedBarOnly, Group = "Display")]
        public string CalculationMode { get; set; }

        [Parameter("Show Live Candle", DefaultValue = true, Group = "Display")]
        public bool ShowLiveCandle { get; set; }

        [Parameter("Update Last Candle On Price Change", DefaultValue = true, Group = "Display")]
        public bool UpdateLastCandleOnPriceChange { get; set; }

        [Parameter("Show Legend", DefaultValue = true, Group = "Display")]
        public bool ShowLegend { get; set; }

        [Parameter("Max Candles Per Time Frame", DefaultValue = 80, MinValue = 1, MaxValue = MaxAllowedCandles, Group = "Display")]
        public int MaxCandlesPerTimeFrame { get; set; }

        [Parameter("Panel Width", DefaultValue = 760, MinValue = 360, MaxValue = 1600, Group = "Display")]
        public int PanelWidth { get; set; }

        [Parameter("Panel Height", DefaultValue = 320, MinValue = 180, MaxValue = 900, Group = "Display")]
        public int PanelHeight { get; set; }

        [Parameter("Show Panel Grid", DefaultValue = true, Group = "Display")]
        public bool ShowPanelGrid { get; set; }

        [Parameter("Body Opacity", DefaultValue = 35, MinValue = 0, MaxValue = 100, Group = "Display")]
        public int BodyOpacity { get; set; }

        [Parameter("Wick Opacity", DefaultValue = 75, MinValue = 0, MaxValue = 100, Group = "Display")]
        public int WickOpacity { get; set; }

        [Parameter("Body Border Opacity", DefaultValue = 85, MinValue = 0, MaxValue = 100, Group = "Display")]
        public int BodyBorderOpacity { get; set; }

        [Parameter("Doji Body Min Ticks", DefaultValue = 1, MinValue = 0, Group = "Display")]
        public int DojiBodyMinTicks { get; set; }

        [Parameter("Refresh Only On Last Bar", DefaultValue = true, Group = "Display")]
        public bool RefreshOnlyOnLastBar { get; set; }

        [Parameter("Show Body", DefaultValue = true, Group = "Display")]
        public bool ShowBody { get; set; }

        [Parameter("Show Wick", DefaultValue = true, Group = "Display")]
        public bool ShowWick { get; set; }

        [Parameter("Show Open Close Labels", DefaultValue = false, Group = "Display")]
        public bool ShowOpenCloseLabels { get; set; }

        [Parameter("Show Price Labels", DefaultValue = false, Group = "Display")]
        public bool ShowPriceLabels { get; set; }

        [Parameter("Min Pixels Per Candle", DefaultValue = 3, MinValue = 1, Group = "Display")]
        public int MinPixelsPerCandle { get; set; }

        [Parameter("Bull Body Color", DefaultValue = "Green", Group = "Colors")]
        public Color BullBodyColor { get; set; }

        [Parameter("Bear Body Color", DefaultValue = "Red", Group = "Colors")]
        public Color BearBodyColor { get; set; }

        [Parameter("Doji Body Color", DefaultValue = "Gray", Group = "Colors")]
        public Color DojiBodyColor { get; set; }

        [Parameter("Live Border Color", DefaultValue = "Yellow", Group = "Colors")]
        public Color LiveBorderColor { get; set; }

        [Parameter("Text Color", DefaultValue = "White", Group = "Colors")]
        public Color TextColor { get; set; }

        [Parameter("Legend Background Color", DefaultValue = "Black", Group = "Colors")]
        public Color LegendBackgroundColor { get; set; }

        [Parameter("5M/30M Accent Color", DefaultValue = "DodgerBlue", Group = "Colors")]
        public Color TimeFrame1AccentColor { get; set; }

        [Parameter("1H Accent Color", DefaultValue = "Gold", Group = "Colors")]
        public Color TimeFrame2AccentColor { get; set; }

        [Parameter("4H Accent Color", DefaultValue = "Magenta", Group = "Colors")]
        public Color TimeFrame3AccentColor { get; set; }

        [Parameter("1D Accent Color", DefaultValue = "Cyan", Group = "Colors")]
        public Color TimeFrame4AccentColor { get; set; }

        [Parameter("5M/30M Max Candles", DefaultValue = 80, MinValue = 1, MaxValue = MaxAllowedCandles, Group = "Selectable Time Frames")]
        public int TimeFrame1MaxCandles { get; set; }

        [Parameter("5M/30M Color Mode", DefaultValue = "BullBear", Group = "Selectable Time Frames")]
        public string TimeFrame1ColorMode { get; set; }

        [Parameter("1H Max Candles", DefaultValue = 60, MinValue = 1, MaxValue = MaxAllowedCandles, Group = "Selectable Time Frames")]
        public int TimeFrame2MaxCandles { get; set; }

        [Parameter("1H Color Mode", DefaultValue = "BullBear", Group = "Selectable Time Frames")]
        public string TimeFrame2ColorMode { get; set; }

        [Parameter("4H Max Candles", DefaultValue = 40, MinValue = 1, MaxValue = MaxAllowedCandles, Group = "Selectable Time Frames")]
        public int TimeFrame3MaxCandles { get; set; }

        [Parameter("4H Color Mode", DefaultValue = "SingleAccent", Group = "Selectable Time Frames")]
        public string TimeFrame3ColorMode { get; set; }

        [Parameter("1D Max Candles", DefaultValue = 20, MinValue = 1, MaxValue = MaxAllowedCandles, Group = "Selectable Time Frames")]
        public int TimeFrame4MaxCandles { get; set; }

        [Parameter("1D Color Mode", DefaultValue = "SingleAccent", Group = "Selectable Time Frames")]
        public string TimeFrame4ColorMode { get; set; }

        private readonly List<TimeFrameCandleContext> _contexts = new List<TimeFrameCandleContext>();
        private ChartDraggable _draggablePanel;
        private StackPanel _panel;
        private Grid _candleFrame;
        private Canvas _priceAxisCanvas;
        private ScrollViewer _candleScrollViewer;
        private Canvas _candleCanvas;
        private ComboBox _timeFrameSelector;
        private TextBlock _legendTitle;
        private TextBlock _legendMeta;
        private readonly List<TextBlock> _legendRows = new List<TextBlock>();
        private string _selectedDisplayTimeFrame = DisplayH4;
        private bool _isValid;
        private string _validationMessage;

        protected override void Initialize()
        {
            _contexts.Clear();
            _legendRows.Clear();

            _isValid = ValidateParameters(out _validationMessage);

            if (_isValid)
            {
                AddSelectableContext(DisplayM5, TimeFrame.Minute5, TimeFrame1MaxCandles, TimeFrame1ColorMode, TimeFrame1AccentColor);
                AddSelectableContext(DisplayM30, TimeFrame.Minute30, TimeFrame1MaxCandles, TimeFrame1ColorMode, TimeFrame1AccentColor);
                AddSelectableContext(DisplayH1, TimeFrame.Hour, TimeFrame2MaxCandles, TimeFrame2ColorMode, TimeFrame2AccentColor);
                AddSelectableContext(DisplayH4, TimeFrame.Hour4, TimeFrame3MaxCandles, TimeFrame3ColorMode, TimeFrame3AccentColor);
                AddSelectableContext(DisplayD1, TimeFrame.Daily, TimeFrame4MaxCandles, TimeFrame4ColorMode, TimeFrame4AccentColor);

                if (_contexts.Count == 0)
                {
                    _isValid = false;
                    _validationMessage = "No enabled target time frame is available.";
                }
            }

            CreateDraggablePanel();

            if (!_isValid)
            {
                Print("MultiTime Candles disabled: {0}", _validationMessage);
                UpdateLegendSafeState(_validationMessage);
                DrawPanelMessage("Safe state: " + _validationMessage, Color.Red);
            }
        }

        public override void Calculate(int index)
        {
            if (RefreshOnlyOnLastBar && !IsLastBar)
                return;

            if (!_isValid)
            {
                UpdateLegendSafeState(_validationMessage);
                return;
            }

            RenderAllContexts();
        }

        private void AddSelectableContext(string displayName, TimeFrame timeFrame, int maxCandles, string colorMode, Color accentColor)
        {
            var targetSpan = EstimateTimeFrameSpan(timeFrame);
            var context = new TimeFrameCandleContext
            {
                Name = displayName,
                TimeFrame = timeFrame,
                Bars = MarketData.GetBars(timeFrame),
                MaxCandles = Math.Min(maxCandles, MaxCandlesPerTimeFrame),
                TargetSpan = targetSpan,
                ColorMode = colorMode,
                AccentColor = accentColor,
                LastStatus = "Waiting"
            };

            _contexts.Add(context);
        }

        private bool ValidateParameters(out string message)
        {
            if (!IsClosedMode() && !IsLiveMode())
                Print("MultiTime Candles: unknown Calculation Mode '{0}', fallback to ClosedBarOnly.", CalculationMode);

            if (!IsInRange(BodyOpacity, 0, 100) || !IsInRange(WickOpacity, 0, 100) || !IsInRange(BodyBorderOpacity, 0, 100))
            {
                message = "Opacity parameters must be between 0 and 100.";
                return false;
            }

            if (MaxCandlesPerTimeFrame <= 0 || MaxCandlesPerTimeFrame > MaxAllowedCandles ||
                TimeFrame1MaxCandles <= 0 || TimeFrame1MaxCandles > MaxAllowedCandles ||
                TimeFrame2MaxCandles <= 0 || TimeFrame2MaxCandles > MaxAllowedCandles ||
                TimeFrame3MaxCandles <= 0 || TimeFrame3MaxCandles > MaxAllowedCandles ||
                TimeFrame4MaxCandles <= 0 || TimeFrame4MaxCandles > MaxAllowedCandles)
            {
                message = "Max candle counts must be between 1 and " + MaxAllowedCandles + ".";
                return false;
            }

            if (DojiBodyMinTicks < 0)
            {
                message = "Doji Body Min Ticks must not be lower than zero.";
                return false;
            }

            if (PanelWidth < 360 || PanelHeight < 180)
            {
                message = "Panel Width and Panel Height are too small.";
                return false;
            }

            message = string.Empty;
            return true;
        }

        private void RenderAllContexts()
        {
            var candles = new List<EmbeddedCandle>();
            var hasPriceRange = false;
            var minPrice = double.MaxValue;
            var maxPrice = double.MinValue;
            var hasTimeRange = false;
            var firstTime = DateTime.MaxValue;
            var lastTime = DateTime.MinValue;

            var selectedContext = GetSelectedContext();
            if (selectedContext != null)
                CollectContextCandles(selectedContext, candles, ref hasPriceRange, ref minPrice, ref maxPrice, ref hasTimeRange, ref firstTime, ref lastTime);

            RedrawCandleCanvas(candles, hasPriceRange, minPrice, maxPrice, hasTimeRange, firstTime, lastTime);
            UpdateLegend();
        }

        private TimeFrameCandleContext GetSelectedContext()
        {
            var selected = string.IsNullOrWhiteSpace(_selectedDisplayTimeFrame) ? DisplayH4 : _selectedDisplayTimeFrame;

            foreach (var context in _contexts)
            {
                if (string.Equals(context.Name, selected, StringComparison.OrdinalIgnoreCase))
                    return context;
            }

            return _contexts.Count > 0 ? _contexts[0] : null;
        }

        private void CollectContextCandles(TimeFrameCandleContext context, List<EmbeddedCandle> candles, ref bool hasPriceRange, ref double minPrice, ref double maxPrice, ref bool hasTimeRange, ref DateTime firstTime, ref DateTime lastTime)
        {
            if (context.Bars == null || context.Bars.Count == 0)
            {
                context.LastStatus = "NoData";
                return;
            }

            var rendered = 0;
            var latestStatus = "NoData";
            var maxCandles = Math.Max(1, Math.Min(context.MaxCandles, MaxAllowedCandles));
            var loadedHistory = EnsureTargetHistoryLoaded(context, maxCandles);
            var endIndex = Math.Max(0, context.Bars.Count - 1);
            var startIndex = Math.Max(0, endIndex - maxCandles + 1);

            for (var barIndex = startIndex; barIndex <= endIndex; barIndex++)
            {
                var candle = BuildEmbeddedCandle(context, barIndex);
                if (candle == null)
                    continue;

                if (!candle.IsClosed && !ShouldDrawLiveCandle())
                    continue;

                IncludePriceRange(candle, ref hasPriceRange, ref minPrice, ref maxPrice);
                IncludeTimeRange(candle, ref hasTimeRange, ref firstTime, ref lastTime);
                candles.Add(candle);
                rendered++;
                latestStatus = candle.IsLive ? "Live " + candle.OpenTime.ToString("MM-dd HH:mm") : "Closed " + candle.OpenTime.ToString("MM-dd HH:mm");

            }

            context.LastStatus = rendered == 0 ? "NoData" : latestStatus + "  Count:" + rendered + (loadedHistory > 0 ? "  Loaded:" + loadedHistory : string.Empty);
        }

        private int EnsureTargetHistoryLoaded(TimeFrameCandleContext context, int minimumBarsNeeded)
        {
            if (context.Bars == null || context.Bars.Count == 0)
                return 0;

            var loadedTotal = 0;

            for (var pass = 0; pass < MaxHistoryLoadPasses; pass++)
            {
                if (context.Bars.Count >= minimumBarsNeeded)
                    break;

                var loaded = context.Bars.LoadMoreHistory();
                if (loaded <= 0)
                    break;

                loadedTotal += loaded;
            }

            return loadedTotal;
        }

        private EmbeddedCandle BuildEmbeddedCandle(TimeFrameCandleContext context, int barIndex)
        {
            if (barIndex < 0 || barIndex >= context.Bars.Count)
                return null;

            var openTime = context.Bars.OpenTimes[barIndex];
            var closeTime = GetCloseTime(context, barIndex);
            var isClosed = IsTargetBarClosed(context, barIndex);
            var isLive = !isClosed;

            var open = context.Bars.OpenPrices[barIndex];
            var high = context.Bars.HighPrices[barIndex];
            var low = context.Bars.LowPrices[barIndex];
            var close = context.Bars.ClosePrices[barIndex];

            if (isLive && UpdateLastCandleOnPriceChange)
            {
                var latestPrice = Bars.ClosePrices.LastValue;
                close = latestPrice;
                high = Math.Max(high, latestPrice);
                low = Math.Min(low, latestPrice);
            }

            if (double.IsNaN(open) || double.IsNaN(high) || double.IsNaN(low) || double.IsNaN(close))
                return null;

            return new EmbeddedCandle
            {
                TimeFrame = context.TimeFrame,
                TimeFrameName = context.Name,
                ColorMode = context.ColorMode,
                AccentColor = context.AccentColor,
                OpenTime = openTime,
                CloseTime = closeTime,
                Open = open,
                High = Math.Max(high, Math.Max(open, close)),
                Low = Math.Min(low, Math.Min(open, close)),
                Close = close,
                IsClosed = isClosed,
                IsLive = isLive
            };
        }

        private void IncludePriceRange(EmbeddedCandle candle, ref bool hasPriceRange, ref double minPrice, ref double maxPrice)
        {
            minPrice = Math.Min(minPrice, candle.Low);
            maxPrice = Math.Max(maxPrice, candle.High);
            hasPriceRange = true;
        }

        private void IncludeTimeRange(EmbeddedCandle candle, ref bool hasTimeRange, ref DateTime firstTime, ref DateTime lastTime)
        {
            if (candle.OpenTime < firstTime)
                firstTime = candle.OpenTime;

            if (candle.CloseTime > lastTime)
                lastTime = candle.CloseTime;

            hasTimeRange = true;
        }

        private void RedrawCandleCanvas(List<EmbeddedCandle> candles, bool hasPriceRange, double minPrice, double maxPrice, bool hasTimeRange, DateTime firstTime, DateTime lastTime)
        {
            var displayCandles = new List<EmbeddedCandle>(candles);
            displayCandles.Reverse();
            var candleSlotWidth = CalculateCandleSlotWidth();
            var canvasWidth = CalculateScrollableCanvasWidth(displayCandles.Count, candleSlotWidth);
            ReplaceCandleCanvas(canvasWidth);

            if (_candleCanvas == null)
                return;

            if (!hasPriceRange || !hasTimeRange || candles.Count == 0)
            {
                DrawPanelFrame(null, null);
                AddCanvasText("No candle data", 10, PlotTopMargin + 18, PlotViewportWidth() - PlotRightMargin - 20, TextColor, 12, FontWeight.ExtraBold);
                return;
            }

            if (lastTime <= firstTime)
                lastTime = firstTime.AddMinutes(1);

            var priceRange = maxPrice - minPrice;
            var padding = Math.Max(Symbol.TickSize * 10, (maxPrice - minPrice) * 0.08);
            if (padding <= 0)
                padding = Math.Max(Symbol.TickSize, Math.Abs(maxPrice) * 0.001);

            var scale = new PanelScale
            {
                StartTime = firstTime,
                EndTime = lastTime,
                BottomPrice = minPrice - padding,
                TopPrice = maxPrice + padding,
                PlotLeft = 0,
                PlotTop = PlotTopMargin,
                PlotWidth = Math.Max(1, canvasWidth - PlotRightMargin),
                PlotHeight = Math.Max(1, PanelHeight - PlotTopMargin - PlotBottomMargin),
                CandleSlotWidth = candleSlotWidth,
                CandleCount = displayCandles.Count
            };

            if (priceRange <= 0)
            {
                scale.BottomPrice = minPrice - Math.Max(Symbol.TickSize, Math.Abs(minPrice) * 0.001);
                scale.TopPrice = maxPrice + Math.Max(Symbol.TickSize, Math.Abs(maxPrice) * 0.001);
            }

            DrawPanelFrame(scale, displayCandles);

            for (var candleIndex = 0; candleIndex < displayCandles.Count; candleIndex++)
                DrawPanelCandle(displayCandles[candleIndex], scale, candleIndex);
        }

        private void DrawPanelCandle(EmbeddedCandle candle, PanelScale scale, int candleIndex)
        {
            var slotLeft = scale.PlotLeft + candleIndex * scale.CandleSlotWidth;
            var slotRight = Math.Min(scale.PlotRight, slotLeft + scale.CandleSlotWidth);
            var intervalWidth = Math.Max(MinPixelsPerCandle, slotRight - slotLeft);
            var centerX = slotLeft + intervalWidth / 2;
            var bodyWidth = Math.Max(MinPixelsPerCandle, intervalWidth * 0.58);

            if (intervalWidth > MinPixelsPerCandle + 2)
                bodyWidth = Math.Min(bodyWidth, intervalWidth - 3);

            bodyWidth = Math.Min(bodyWidth, Math.Max(1, intervalWidth));

            var bodyLeft = Clamp(centerX - bodyWidth / 2, slotLeft + 1, slotRight - bodyWidth - 1);
            var highY = PriceToPanelY(candle.High, scale);
            var lowY = PriceToPanelY(candle.Low, scale);
            var openY = PriceToPanelY(candle.Open, scale);
            var closeY = PriceToPanelY(candle.Close, scale);
            var bodyTop = Math.Min(openY, closeY);
            var bodyHeight = Math.Abs(openY - closeY);
            var color = SelectCandleColor(candle);
            var bodyColor = WithOpacity(color, BodyOpacity);
            var wickColor = WithOpacity(color, WickOpacity);
            var borderColor = candle.IsLive ? LiveBorderColor : WithOpacity(color, BodyBorderOpacity);

            if (bodyHeight < 1.5)
            {
                var centerY = (openY + closeY) / 2;
                bodyTop = centerY - 0.75;
                bodyHeight = 1.5;
            }

            if (ShowWick)
                AddCanvasLine(centerX, highY, centerX, lowY, wickColor, 1, candle.IsLive);

            if (ShowBody)
                AddCanvasRectangle(bodyLeft, bodyTop, bodyWidth, bodyHeight, bodyColor, borderColor, candle.IsLive);

            if (ShowOpenCloseLabels || ShowPriceLabels)
            {
                AddCanvasText("O " + FormatPrice(candle.Open), Math.Min(scale.PlotRight - 72, bodyLeft + bodyWidth + 3), openY - 8, 70, TextColor, 9, FontWeight.Normal);
                AddCanvasText("C " + FormatPrice(candle.Close), Math.Min(scale.PlotRight - 72, bodyLeft + bodyWidth + 3), closeY - 8, 70, TextColor, 9, FontWeight.Normal);
            }
        }

        private void DrawPanelFrame(PanelScale scale, IList<EmbeddedCandle> displayCandles)
        {
            var axisRight = PlotLeftMargin - 1;
            var plotLeft = 0.0;
            var plotTop = PlotTopMargin;
            var plotWidth = scale == null ? Math.Max(1, PlotViewportWidth() - PlotRightMargin) : scale.PlotWidth;
            var plotHeight = Math.Max(1, PanelHeight - PlotTopMargin - PlotBottomMargin);
            var plotRight = plotLeft + plotWidth;
            var plotBottom = plotTop + plotHeight;
            var borderColor = WithOpacity(TextColor, 70);
            var gridColor = WithOpacity(TextColor, 22);

            AddAxisLine(axisRight, plotTop, axisRight, plotBottom, borderColor, 1, false);
            AddAxisLine(0, plotTop, axisRight, plotTop, borderColor, 1, false);
            AddAxisLine(0, plotBottom, axisRight, plotBottom, borderColor, 1, false);
            AddAxisText("Price", 6, plotTop - 2, 56, TextColor, 10, FontWeight.ExtraBold);

            AddCanvasLine(plotLeft, plotTop, plotRight, plotTop, borderColor, 1, false);
            AddCanvasLine(plotLeft, plotBottom, plotRight, plotBottom, borderColor, 1, false);
            AddCanvasLine(plotLeft, plotTop, plotLeft, plotBottom, borderColor, 1, false);
            AddCanvasLine(plotRight, plotTop, plotRight, plotBottom, borderColor, 1, false);
            AddCanvasText("Time", Math.Max(plotLeft, plotRight - 48), plotBottom + 17, 48, TextColor, 10, FontWeight.ExtraBold);

            if (scale == null)
                return;

            const int priceSteps = 4;
            for (var step = 0; step <= priceSteps; step++)
            {
                var fraction = step / (double)priceSteps;
                var y = plotTop + plotHeight * fraction;
                var price = scale.TopPrice - (scale.TopPrice - scale.BottomPrice) * fraction;

                if (ShowPanelGrid && step > 0 && step < priceSteps)
                    AddCanvasLine(plotLeft, y, plotRight, y, gridColor, 1, false);

                AddAxisLine(axisRight - 5, y, axisRight, y, borderColor, 1, false);
                AddAxisText(FormatPrice(price), 4, y - 8, PlotLeftMargin - 8, TextColor, 9, FontWeight.Normal);
            }

            if (displayCandles == null || displayCandles.Count == 0)
                return;

            var timeSteps = Math.Min(6, displayCandles.Count);
            for (var step = 0; step <= timeSteps; step++)
            {
                var fraction = step / (double)timeSteps;
                var candleIndex = Math.Min(displayCandles.Count - 1, (int)Math.Round((displayCandles.Count - 1) * fraction));
                var x = CandleIndexToPanelX(candleIndex, scale);
                var time = displayCandles[candleIndex].OpenTime;

                if (ShowPanelGrid && step > 0 && step < timeSteps)
                    AddCanvasLine(x, plotTop, x, plotBottom, gridColor, 1, false);

                AddCanvasText(time.ToString("MM-dd HH:mm"), Clamp(x - 38, plotLeft, plotRight - 76), plotBottom + 3, 76, TextColor, 9, FontWeight.Normal);
            }
        }

        private void ReplaceCandleCanvas(double canvasWidth)
        {
            if (_candleScrollViewer == null)
                return;

            if (_candleFrame != null && _priceAxisCanvas != null && _candleFrame.HasChild(_priceAxisCanvas))
                _candleFrame.RemoveChild(_priceAxisCanvas);

            _priceAxisCanvas = new Canvas
            {
                Width = PlotLeftMargin,
                Height = PanelHeight,
                BackgroundColor = WithOpacity(LegendBackgroundColor, 76),
                Opacity = 0.96,
                IsHitTestVisible = false
            };

            if (_candleFrame != null)
                _candleFrame.AddChild(_priceAxisCanvas, 0, 0);

            _candleCanvas = new Canvas
            {
                Width = Math.Max(PlotViewportWidth(), canvasWidth),
                Height = PanelHeight,
                BackgroundColor = WithOpacity(LegendBackgroundColor, 76),
                Opacity = 0.96,
                IsHitTestVisible = true
            };

            _candleScrollViewer.Content = _candleCanvas;
        }

        private void DrawPanelMessage(string message, Color color)
        {
            ReplaceCandleCanvas(PlotViewportWidth());
            DrawPanelFrame(null, null);
            AddCanvasText(message, 10, PlotTopMargin + 18, PlotViewportWidth() - PlotRightMargin - 20, color, 12, FontWeight.ExtraBold);
        }

        private void AddCanvasLine(double x1, double y1, double x2, double y2, Color color, double thickness, bool dashed)
        {
            AddCanvasLine(_candleCanvas, x1, y1, x2, y2, color, thickness, dashed);
        }

        private void AddAxisLine(double x1, double y1, double x2, double y2, Color color, double thickness, bool dashed)
        {
            AddCanvasLine(_priceAxisCanvas, x1, y1, x2, y2, color, thickness, dashed);
        }

        private void AddCanvasLine(Canvas targetCanvas, double x1, double y1, double x2, double y2, Color color, double thickness, bool dashed)
        {
            if (targetCanvas == null)
                return;

            var line = new Line
            {
                X1 = x1,
                Y1 = y1,
                X2 = x2,
                Y2 = y2,
                StrokeColor = color,
                StrokeThickness = thickness,
                IsHitTestVisible = false
            };

            if (dashed)
                line.StrokeDashArray = new[] { 3.0, 3.0 };

            targetCanvas.AddChild(line);
        }

        private void AddCanvasRectangle(double left, double top, double width, double height, Color fillColor, Color strokeColor, bool dashed)
        {
            if (_candleCanvas == null)
                return;

            var rectangle = new Rectangle
            {
                Left = left,
                Top = top,
                Width = Math.Max(1, width),
                Height = Math.Max(1, height),
                FillColor = fillColor,
                StrokeColor = strokeColor,
                StrokeThickness = 1,
                IsHitTestVisible = false
            };

            if (dashed)
                rectangle.StrokeDashArray = new[] { 3.0, 3.0 };

            _candleCanvas.AddChild(rectangle);
        }

        private void AddCanvasText(string text, double left, double top, double width, Color color, double fontSize, FontWeight fontWeight)
        {
            AddCanvasText(_candleCanvas, text, left, top, width, color, fontSize, fontWeight);
        }

        private void AddAxisText(string text, double left, double top, double width, Color color, double fontSize, FontWeight fontWeight)
        {
            AddCanvasText(_priceAxisCanvas, text, left, top, width, color, fontSize, fontWeight);
        }

        private void AddCanvasText(Canvas targetCanvas, string text, double left, double top, double width, Color color, double fontSize, FontWeight fontWeight)
        {
            if (targetCanvas == null)
                return;

            var textBlock = new TextBlock
            {
                Text = text,
                Left = left,
                Top = top,
                Width = Math.Max(12, width),
                Height = fontSize + 8,
                ForegroundColor = color,
                FontSize = fontSize,
                FontWeight = fontWeight,
                IsHitTestVisible = false
            };

            targetCanvas.AddChild(textBlock);
        }

        private double PlotViewportWidth()
        {
            return Math.Max(1, PanelWidth - PlotLeftMargin);
        }

        private double CalculateCandleSlotWidth()
        {
            return Math.Max(14, MinPixelsPerCandle * 6.0);
        }

        private double CalculateScrollableCanvasWidth(int candleCount, double candleSlotWidth)
        {
            var candleWidth = Math.Max(0, candleCount) * Math.Max(1, candleSlotWidth);
            return Math.Max(PlotViewportWidth(), candleWidth + PlotRightMargin);
        }

        private double CandleIndexToPanelX(int candleIndex, PanelScale scale)
        {
            return Clamp(scale.PlotLeft + candleIndex * scale.CandleSlotWidth + scale.CandleSlotWidth / 2, scale.PlotLeft, scale.PlotRight);
        }

        private double TimeToPanelX(DateTime time, PanelScale scale)
        {
            var totalSeconds = Math.Max(1, (scale.EndTime - scale.StartTime).TotalSeconds);
            var seconds = (time - scale.StartTime).TotalSeconds;
            return Clamp(scale.PlotLeft + scale.PlotWidth * seconds / totalSeconds, scale.PlotLeft, scale.PlotRight);
        }

        private double PriceToPanelY(double price, PanelScale scale)
        {
            var priceRange = Math.Max(Symbol.TickSize, scale.TopPrice - scale.BottomPrice);
            return Clamp(scale.PlotTop + scale.PlotHeight * (scale.TopPrice - price) / priceRange, scale.PlotTop, scale.PlotBottom);
        }

        private Color SelectCandleColor(EmbeddedCandle candle)
        {
            if (IsDoji(candle))
                return UseSingleAccent(candle.ColorMode) ? candle.AccentColor : DojiBodyColor;

            if (UseSingleAccent(candle.ColorMode))
                return candle.AccentColor;

            return candle.Close >= candle.Open ? BullBodyColor : BearBodyColor;
        }

        private bool IsDoji(EmbeddedCandle candle)
        {
            var minHeight = Math.Max(0, DojiBodyMinTicks) * Symbol.TickSize;
            return Math.Abs(candle.Close - candle.Open) <= minHeight;
        }

        private bool UseSingleAccent(string colorMode)
        {
            return string.Equals(colorMode, "SingleAccent", StringComparison.OrdinalIgnoreCase);
        }

        private bool ShouldDrawLiveCandle()
        {
            return IsLiveMode() || ShowLiveCandle;
        }

        private bool IsTargetBarClosed(TimeFrameCandleContext context, int barIndex)
        {
            return barIndex < context.Bars.Count - 1;
        }

        private DateTime GetCloseTime(TimeFrameCandleContext context, int barIndex)
        {
            if (barIndex + 1 < context.Bars.Count)
                return context.Bars.OpenTimes[barIndex + 1];

            if (context.TargetSpan > TimeSpan.Zero)
                return context.Bars.OpenTimes[barIndex].Add(context.TargetSpan);

            return Bars.OpenTimes.LastValue;
        }

        private void CreateDraggablePanel()
        {
            _panel = new StackPanel
            {
                Orientation = Orientation.Vertical,
                BackgroundColor = WithOpacity(LegendBackgroundColor, 84),
                Opacity = 0.92,
                Width = PanelWidth
            };

            var header = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Width = PanelWidth
            };

            if (ShowLegend)
            {
                _legendTitle = CreateLegendText("MultiTime Candles " + SymbolName, TextColor, FontWeight.ExtraBold, Math.Max(160, PanelWidth - 110));
                _legendMeta = CreateLegendText("Waiting for data...", TextColor, FontWeight.Normal);
                header.AddChild(_legendTitle);
            }

            _timeFrameSelector = CreateTimeFrameSelector();
            header.AddChild(_timeFrameSelector);
            _panel.AddChild(header);

            if (ShowLegend)
                _panel.AddChild(_legendMeta);

            _candleFrame = new Grid(1, 2)
            {
                Width = PanelWidth,
                Height = PanelHeight,
                BackgroundColor = WithOpacity(LegendBackgroundColor, 76),
                Opacity = 0.96
            };

            _candleFrame.Columns[0].SetWidthInPixels(PlotLeftMargin);
            _candleFrame.Columns[1].SetWidthInPixels(PlotViewportWidth());

            _candleScrollViewer = new ScrollViewer
            {
                Width = PlotViewportWidth(),
                Height = PanelHeight,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Visible,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                BackgroundColor = WithOpacity(LegendBackgroundColor, 76),
                Opacity = 0.96,
                IsHitTestVisible = true
            };

            _candleFrame.AddChild(_candleScrollViewer, 0, 1);
            _panel.AddChild(_candleFrame);

            if (ShowLegend)
            {
                var row = CreateLegendText(_selectedDisplayTimeFrame + ": Waiting", TextColor, FontWeight.Normal);
                _legendRows.Add(row);
                _panel.AddChild(row);
            }

            _draggablePanel = Chart.Draggables.Add();
            _draggablePanel.ShowGrip = true;
            _draggablePanel.X = 16;
            _draggablePanel.Y = 48;
            _draggablePanel.Child = _panel;

            ReplaceCandleCanvas(PlotViewportWidth());
        }

        private TextBlock CreateLegendText(string text, Color color, FontWeight weight)
        {
            return CreateLegendText(text, color, weight, PanelWidth);
        }

        private TextBlock CreateLegendText(string text, Color color, FontWeight weight, double width)
        {
            return new TextBlock
            {
                Text = text,
                ForegroundColor = color,
                FontSize = LegendFontSize,
                FontWeight = weight,
                Margin = 4,
                Width = width,
                TextWrapping = TextWrapping.Wrap
            };
        }

        private ComboBox CreateTimeFrameSelector()
        {
            var comboBox = new ComboBox
            {
                Width = 86,
                Height = 26,
                Margin = 4
            };

            comboBox.AddItem(DisplayM5);
            comboBox.AddItem(DisplayM30);
            comboBox.AddItem(DisplayH1);
            comboBox.AddItem(DisplayH4);
            comboBox.AddItem(DisplayD1);
            comboBox.SelectedItem = _selectedDisplayTimeFrame;
            comboBox.SelectedItemChanged += args =>
            {
                if (string.IsNullOrWhiteSpace(args.SelectedItem))
                    return;

                _selectedDisplayTimeFrame = args.SelectedItem;

                if (_isValid)
                    RenderAllContexts();
            };

            return comboBox;
        }

        private void UpdateLegend()
        {
            if (!ShowLegend || _panel == null)
                return;

            _legendTitle.Text = "MultiTime Candles " + SymbolName;
            _legendTitle.ForegroundColor = TextColor;
            _legendMeta.Text = "Chart TF: " + FormatTimeFrameName(Bars.TimeFrame) + "  Mode: " + CurrentModeName() + "  Last: " + Bars.OpenTimes.LastValue.ToString("MM-dd HH:mm");
            _legendMeta.ForegroundColor = TextColor;

            var selectedContext = GetSelectedContext();
            if (_legendRows.Count > 0 && selectedContext != null)
            {
                _legendRows[0].Text = selectedContext.Name + ": " + selectedContext.LastStatus;
                _legendRows[0].ForegroundColor = selectedContext.LastStatus.StartsWith("Live", StringComparison.OrdinalIgnoreCase) ? LiveBorderColor : TextColor;
            }
        }

        private void UpdateLegendSafeState(string message)
        {
            if (!ShowLegend || _panel == null)
                return;

            _legendTitle.Text = "MultiTime Candles " + SymbolName;
            _legendMeta.Text = "Safe state: " + message;
            _legendMeta.ForegroundColor = Color.Red;
        }

        private Color WithOpacity(Color color, int opacityPercent)
        {
            var opacity = Math.Max(0, Math.Min(100, opacityPercent));
            var alpha = (int)Math.Round(255.0 * opacity / 100.0);
            return Color.FromArgb(alpha, color);
        }

        private string FormatPrice(double price)
        {
            return price.ToString("F" + Symbol.Digits);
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
            return IsLiveMode() ? ModeLiveBar : ModeClosedBarOnly;
        }

        private static bool IsInRange(int value, int minValue, int maxValue)
        {
            return value >= minValue && value <= maxValue;
        }

        private static double Clamp(double value, double minValue, double maxValue)
        {
            if (maxValue < minValue)
                return minValue;

            if (value < minValue)
                return minValue;

            if (value > maxValue)
                return maxValue;

            return value;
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

        private static TimeSpan EstimateTimeFrameSpan(TimeFrame timeFrame)
        {
            var name = timeFrame.ToString();

            if (name.StartsWith("Minute", StringComparison.Ordinal))
            {
                int minutes;
                if (int.TryParse(name.Substring("Minute".Length), out minutes))
                    return TimeSpan.FromMinutes(minutes);
            }

            if (name == "Hour")
                return TimeSpan.FromHours(1);

            if (name.StartsWith("Hour", StringComparison.Ordinal))
            {
                int hours;
                if (int.TryParse(name.Substring("Hour".Length), out hours))
                    return TimeSpan.FromHours(hours);
            }

            if (name == "Daily")
                return TimeSpan.FromDays(1);

            if (name == "Weekly")
                return TimeSpan.FromDays(7);

            if (name == "Monthly")
                return TimeSpan.FromDays(31);

            return TimeSpan.Zero;
        }

        private sealed class TimeFrameCandleContext
        {
            public string Name { get; set; }
            public TimeFrame TimeFrame { get; set; }
            public Bars Bars { get; set; }
            public int MaxCandles { get; set; }
            public TimeSpan TargetSpan { get; set; }
            public string ColorMode { get; set; }
            public Color AccentColor { get; set; }
            public string LastStatus { get; set; }
        }

        private sealed class EmbeddedCandle
        {
            public TimeFrame TimeFrame { get; set; }
            public string TimeFrameName { get; set; }
            public string ColorMode { get; set; }
            public Color AccentColor { get; set; }
            public DateTime OpenTime { get; set; }
            public DateTime CloseTime { get; set; }
            public double Open { get; set; }
            public double High { get; set; }
            public double Low { get; set; }
            public double Close { get; set; }
            public bool IsClosed { get; set; }
            public bool IsLive { get; set; }

            public bool Intersects(DateTime start, DateTime end)
            {
                return OpenTime <= end && CloseTime >= start;
            }
        }

        private sealed class PanelScale
        {
            public DateTime StartTime { get; set; }
            public DateTime EndTime { get; set; }
            public double BottomPrice { get; set; }
            public double TopPrice { get; set; }
            public double PlotLeft { get; set; }
            public double PlotTop { get; set; }
            public double PlotWidth { get; set; }
            public double PlotHeight { get; set; }
            public double CandleSlotWidth { get; set; }
            public int CandleCount { get; set; }

            public double PlotRight
            {
                get { return PlotLeft + PlotWidth; }
            }

            public double PlotBottom
            {
                get { return PlotTop + PlotHeight; }
            }
        }
    }
}
