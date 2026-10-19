using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using cAlgo.API;
using cAlgo.API.Indicators;
using HttpMethod = System.Net.Http.HttpMethod;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
    public class GptCbot : Robot
    {
        private const string DefaultLabel = "GptCbot";
        private const string OpenAiUrl = "http://10.50.8.46:8080/v1/responses";

        private static readonly HttpClient SharedHttpClient = CreateHttpClient();

        private ExponentialMovingAverage _fastEma;
        private ExponentialMovingAverage _slowEma;
        private RelativeStrengthIndex _rsi;
        private double _volumeInUnits;
        private int _lastRequestedBarIndex = -1;
        private DateTime _lastRequestTimeUtc = DateTime.MinValue;
        private bool _isRequestInFlight;

        [Parameter("OpenAI API Key", DefaultValue = "Bearer sk-57ceb0102e125b55305562e5630c278c6df4a85e3ef50c1cd9a0af6e95523538", Group = "OpenAI")]
        public string OpenAiApiKey { get; set; }

        [Parameter("Model", DefaultValue = "gpt-4o-mini", Group = "OpenAI")]
        public string OpenAiModel { get; set; }

        [Parameter("System Prompt", DefaultValue = "You are a conservative FX trading assistant. Prefer hold when the signal is weak or mixed.", Group = "OpenAI")]
        public string SystemPrompt { get; set; }

        [Parameter("Max Output Tokens", DefaultValue = 300, MinValue = 100, MaxValue = 1200, Step = 10, Group = "OpenAI")]
        public int MaxOutputTokens { get; set; }

        [Parameter("Volume (Lots)", DefaultValue = 0.01, MinValue = 0.01, Step = 0.01, Group = "Trade")]
        public double VolumeInLots { get; set; }

        [Parameter("Label", DefaultValue = DefaultLabel, Group = "Trade")]
        public string Label { get; set; }

        [Parameter("Allow Order Execution", DefaultValue = false, Group = "Trade")]
        public bool AllowOrderExecution { get; set; }

        [Parameter("Close Opposite First", DefaultValue = true, Group = "Trade")]
        public bool CloseOppositeFirst { get; set; }

        [Parameter("Min Confidence", DefaultValue = 70, MinValue = 0, MaxValue = 100, Step = 1, Group = "Trade")]
        public int MinConfidence { get; set; }

        [Parameter("Fallback SL (Pips)", DefaultValue = 30, MinValue = 1, MaxValue = 1000, Step = 1, Group = "Risk")]
        public double FallbackStopLossPips { get; set; }

        [Parameter("Fallback TP (Pips)", DefaultValue = 60, MinValue = 1, MaxValue = 2000, Step = 1, Group = "Risk")]
        public double FallbackTakeProfitPips { get; set; }

        [Parameter("Max Spread (Pips)", DefaultValue = 3.0, MinValue = 0.1, MaxValue = 50.0, Step = 0.1, Group = "Risk")]
        public double MaxSpreadPips { get; set; }

        [Parameter("Request Every N Bars", DefaultValue = 1, MinValue = 1, MaxValue = 100, Step = 1, Group = "Timing")]
        public int RequestEveryNBars { get; set; }

        [Parameter("Cooldown Minutes", DefaultValue = 5, MinValue = 0, MaxValue = 1440, Step = 1, Group = "Timing")]
        public int CooldownMinutes { get; set; }

        [Parameter("Lookback Bars", DefaultValue = 20, MinValue = 10, MaxValue = 100, Step = 1, Group = "Timing")]
        public int LookbackBars { get; set; }

        [Parameter("Fast EMA", DefaultValue = 9, MinValue = 2, MaxValue = 100, Step = 1, Group = "Indicators")]
        public int FastEmaPeriod { get; set; }

        [Parameter("Slow EMA", DefaultValue = 21, MinValue = 3, MaxValue = 200, Step = 1, Group = "Indicators")]
        public int SlowEmaPeriod { get; set; }

        [Parameter("RSI Period", DefaultValue = 14, MinValue = 2, MaxValue = 100, Step = 1, Group = "Indicators")]
        public int RsiPeriod { get; set; }

        protected override void OnStart()
        {
            if (FastEmaPeriod >= SlowEmaPeriod)
            {
                Print("Fast EMA must be smaller than Slow EMA.");
                Stop();
                return;
            }

            var apiKey = ResolveApiKey();
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Print("OpenAI API key is missing. Fill the parameter or set OPENAI_API_KEY.");
                Stop();
                return;
            }

            _volumeInUnits = Symbol.QuantityToVolumeInUnits(VolumeInLots);
            _fastEma = Indicators.ExponentialMovingAverage(Bars.ClosePrices, FastEmaPeriod);
            _slowEma = Indicators.ExponentialMovingAverage(Bars.ClosePrices, SlowEmaPeriod);
            _rsi = Indicators.RelativeStrengthIndex(Bars.ClosePrices, RsiPeriod);

            Print("GptCbot started on {0} {1}. Order execution: {2}", SymbolName, Bars.TimeFrame, AllowOrderExecution ? "enabled" : "disabled");
        }

        protected override void OnBarClosed()
        {
            if (_isRequestInFlight)
                return;

            if (Bars.Count < LookbackBars + 2)
                return;

            if ((Bars.Count - 1) % RequestEveryNBars != 0)
                return;

            if (_lastRequestedBarIndex == Bars.Count - 1)
                return;

            if (CooldownMinutes > 0 && Server.TimeInUtc < _lastRequestTimeUtc.AddMinutes(CooldownMinutes))
                return;

            _lastRequestedBarIndex = Bars.Count - 1;
            _lastRequestTimeUtc = Server.TimeInUtc;
            EvaluateAndTradeAsync();
        }

        private async void EvaluateAndTradeAsync()
        {
            _isRequestInFlight = true;

            try
            {
                var spreadInPips = Symbol.Spread / Symbol.PipSize;
                if (spreadInPips > MaxSpreadPips)
                {
                    Print("Spread {0:F2} pips is above Max Spread {1:F2}. Skip AI request.", spreadInPips, MaxSpreadPips);
                    return;
                }

                var requestJson = BuildOpenAiRequest();
                var rawResponse = await SendOpenAiRequestAsync(requestJson);
                var decision = ParseDecision(rawResponse);

                Print("AI decision: action={0}, confidence={1}, reason={2}", decision.Action, decision.Confidence, decision.Reasoning);

                if (!AllowOrderExecution)
                {
                    Print("Allow Order Execution is false. Decision logged only.");
                    return;
                }

                if (decision.Confidence < MinConfidence)
                {
                    Print("AI confidence {0} is below Min Confidence {1}. Skip execution.", decision.Confidence, MinConfidence);
                    return;
                }

                ExecuteDecision(decision);
            }
            catch (Exception ex)
            {
                Print("AI trading flow failed: {0}", ex.Message);
            }
            finally
            {
                _isRequestInFlight = false;
            }
        }

        private string BuildOpenAiRequest()
        {
            var payload = new
            {
                model = OpenAiModel,
                instructions = BuildInstructions(),
                input = BuildUserInput(),
                max_output_tokens = MaxOutputTokens,
                text = new
                {
                    format = new
                    {
                        type = "json_schema",
                        name = "trade_decision",
                        strict = true,
                        schema = BuildDecisionSchema()
                    }
                }
            };

            return JsonSerializer.Serialize(payload);
        }

        private object BuildDecisionSchema()
        {
            return new
            {
                type = "object",
                additionalProperties = false,
                properties = new
                {
                    action = new
                    {
                        type = "string",
                        @enum = new[] { "buy", "sell", "hold", "close_all" }
                    },
                    confidence = new
                    {
                        type = "integer",
                        minimum = 0,
                        maximum = 100
                    },
                    stop_loss_pips = new
                    {
                        type = "number",
                        minimum = 0,
                        maximum = 5000
                    },
                    take_profit_pips = new
                    {
                        type = "number",
                        minimum = 0,
                        maximum = 5000
                    },
                    reasoning = new
                    {
                        type = "string"
                    }
                },
                required = new[] { "action", "confidence", "stop_loss_pips", "take_profit_pips", "reasoning" }
            };
        }

        private object[] BuildUserInput()
        {
            return new object[]
            {
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new
                        {
                            type = "input_text",
                            text = BuildMarketSnapshotJson()
                        }
                    }
                }
            };
        }

        private string BuildInstructions()
        {
            var builder = new StringBuilder();
            builder.AppendLine("Return JSON only.");
            builder.AppendLine("You are deciding whether this cTrader robot should buy, sell, hold, or close_all.");
            builder.AppendLine("Use only the supplied market snapshot.");
            builder.AppendLine("Prefer hold if the edge is weak, spread is high, or data is mixed.");
            builder.AppendLine("Do not recommend averaging down or martingale behavior.");
            builder.AppendLine("If action is hold or close_all, stop_loss_pips and take_profit_pips can be 0.");

            if (!string.IsNullOrWhiteSpace(SystemPrompt))
                builder.AppendLine(SystemPrompt);

            return builder.ToString().Trim();
        }

        private string BuildMarketSnapshotJson()
        {
            var bars = new List<object>();
            var startIndex = Math.Max(1, Bars.Count - LookbackBars - 1);
            var endIndex = Bars.Count - 2;

            for (var index = startIndex; index <= endIndex; index++)
            {
                bars.Add(new
                {
                    open_time_utc = Bars.OpenTimes[index].ToUniversalTime().ToString("O"),
                    open = RoundPrice(Bars.OpenPrices[index]),
                    high = RoundPrice(Bars.HighPrices[index]),
                    low = RoundPrice(Bars.LowPrices[index]),
                    close = RoundPrice(Bars.ClosePrices[index]),
                    tick_volume = Bars.TickVolumes[index]
                });
            }

            var positions = Positions.FindAll(Label, SymbolName)
                .Select(position => new
                {
                    id = position.Id,
                    trade_type = position.TradeType.ToString().ToLowerInvariant(),
                    volume_in_units = position.VolumeInUnits,
                    entry_price = RoundPrice(position.EntryPrice),
                    gross_profit = Math.Round(position.GrossProfit, 2),
                    pips = Math.Round(position.Pips, 1)
                })
                .ToArray();

            var lastClosedBarIndex = Bars.Count - 2;
            var snapshot = new
            {
                timestamp_utc = Server.TimeInUtc.ToString("O"),
                symbol = SymbolName,
                timeframe = Bars.TimeFrame.ToString(),
                bid = RoundPrice(Symbol.Bid),
                ask = RoundPrice(Symbol.Ask),
                spread_pips = Math.Round(Symbol.Spread / Symbol.PipSize, 2),
                pip_size = Symbol.PipSize,
                digits = Symbol.Digits,
                account = new
                {
                    balance = Math.Round(Account.Balance, 2),
                    equity = Math.Round(Account.Equity, 2),
                    free_margin = Math.Round(Account.FreeMargin, 2)
                },
                indicators = new
                {
                    fast_ema = Math.Round(_fastEma.Result[lastClosedBarIndex], Symbol.Digits),
                    slow_ema = Math.Round(_slowEma.Result[lastClosedBarIndex], Symbol.Digits),
                    rsi = Math.Round(_rsi.Result[lastClosedBarIndex], 2)
                },
                existing_positions = positions,
                bars = bars
            };

            return JsonSerializer.Serialize(snapshot);
        }

        private async Task<string> SendOpenAiRequestAsync(string requestJson)
        {
            var apiKey = ResolveApiKey();
            var request = new HttpRequestMessage(HttpMethod.Post, OpenAiUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            request.Content = new StringContent(requestJson, Encoding.UTF8, "application/json");

            var response = await SharedHttpClient.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture, "OpenAI request failed: HTTP {0}, body: {1}", (int)response.StatusCode, body));

            return body;
        }

        private TradeDecision ParseDecision(string rawResponse)
        {
            using (var document = JsonDocument.Parse(rawResponse))
            {
                JsonElement root = document.RootElement;

                string refusal;
                if (TryGetRefusal(root, out refusal))
                    throw new InvalidOperationException("Model refused the trading request: " + refusal);

                string outputText;
                if (!TryGetOutputText(root, out outputText))
                    throw new InvalidOperationException("OpenAI response did not contain output text.");

                using (var decisionDocument = JsonDocument.Parse(outputText))
                {
                    JsonElement decisionRoot = decisionDocument.RootElement;
                    return new TradeDecision
                    {
                        Action = GetRequiredString(decisionRoot, "action"),
                        Confidence = GetRequiredInt32(decisionRoot, "confidence"),
                        StopLossPips = GetRequiredDouble(decisionRoot, "stop_loss_pips"),
                        TakeProfitPips = GetRequiredDouble(decisionRoot, "take_profit_pips"),
                        Reasoning = GetRequiredString(decisionRoot, "reasoning")
                    };
                }
            }
        }

        private bool TryGetRefusal(JsonElement root, out string refusal)
        {
            refusal = null;

            JsonElement output;
            if (!root.TryGetProperty("output", out output) || output.ValueKind != JsonValueKind.Array)
                return false;

            foreach (var item in output.EnumerateArray())
            {
                JsonElement content;
                if (!item.TryGetProperty("content", out content) || content.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (var part in content.EnumerateArray())
                {
                    JsonElement refusalElement;
                    if (part.TryGetProperty("refusal", out refusalElement) && refusalElement.ValueKind == JsonValueKind.String)
                    {
                        refusal = refusalElement.GetString();
                        return true;
                    }
                }
            }

            return false;
        }

        private bool TryGetOutputText(JsonElement root, out string outputText)
        {
            outputText = null;

            JsonElement output;
            if (!root.TryGetProperty("output", out output) || output.ValueKind != JsonValueKind.Array)
                return false;

            foreach (var item in output.EnumerateArray())
            {
                JsonElement content;
                if (!item.TryGetProperty("content", out content) || content.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (var part in content.EnumerateArray())
                {
                    JsonElement textElement;
                    if (part.TryGetProperty("text", out textElement) && textElement.ValueKind == JsonValueKind.String)
                    {
                        outputText = textElement.GetString();
                        return true;
                    }
                }
            }

            return false;
        }

        private void ExecuteDecision(TradeDecision decision)
        {
            var action = decision.Action == null ? string.Empty : decision.Action.Trim().ToLowerInvariant();

            if (action == "hold")
            {
                Print("AI chose hold. No order will be sent.");
                return;
            }

            if (action == "close_all")
            {
                CloseManagedPositions();
                return;
            }

            if (action != "buy" && action != "sell")
                throw new InvalidOperationException("Unsupported action: " + decision.Action);

            var tradeType = action == "buy" ? TradeType.Buy : TradeType.Sell;
            var oppositeType = tradeType == TradeType.Buy ? TradeType.Sell : TradeType.Buy;
            var sameDirectionPositions = Positions.FindAll(Label, SymbolName, tradeType);
            var oppositePositions = Positions.FindAll(Label, SymbolName, oppositeType);

            if (sameDirectionPositions.Length > 0)
            {
                Print("A {0} position already exists for label {1}. Skip duplicate entry.", tradeType, Label);
                return;
            }

            if (oppositePositions.Length > 0)
            {
                if (!CloseOppositeFirst)
                {
                    Print("Opposite positions exist and Close Opposite First is disabled. Skip new entry.");
                    return;
                }

                foreach (var position in oppositePositions)
                    ClosePosition(position);
            }

            var stopLoss = decision.StopLossPips > 0 ? decision.StopLossPips : FallbackStopLossPips;
            var takeProfit = decision.TakeProfitPips > 0 ? decision.TakeProfitPips : FallbackTakeProfitPips;
            var normalizedStopLoss = NormalizeRiskPips(stopLoss);
            var normalizedTakeProfit = NormalizeRiskPips(takeProfit);

            var result = ExecuteMarketOrder(tradeType, SymbolName, _volumeInUnits, Label, normalizedStopLoss, normalizedTakeProfit);
            if (!result.IsSuccessful)
                Print("Order failed: {0}", result.Error);
        }

        private void CloseManagedPositions()
        {
            var positions = Positions.FindAll(Label, SymbolName);
            foreach (var position in positions)
                ClosePosition(position);

            Print("Closed {0} managed position(s).", positions.Length);
        }

        private double NormalizeRiskPips(double value)
        {
            return Math.Round(Math.Max(0, value), 1);
        }

        private string ResolveApiKey()
        {
            if (!string.IsNullOrWhiteSpace(OpenAiApiKey))
                return OpenAiApiKey.Trim();

            var environmentValue = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
            return string.IsNullOrWhiteSpace(environmentValue) ? string.Empty : environmentValue.Trim();
        }

        private double RoundPrice(double value)
        {
            return Math.Round(value, Symbol.Digits);
        }

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient();
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            return client;
        }

        private static string GetRequiredString(JsonElement element, string propertyName)
        {
            JsonElement property;
            if (!element.TryGetProperty(propertyName, out property) || property.ValueKind != JsonValueKind.String)
                throw new InvalidOperationException("Missing string property: " + propertyName);

            return property.GetString();
        }

        private static int GetRequiredInt32(JsonElement element, string propertyName)
        {
            JsonElement property;
            if (!element.TryGetProperty(propertyName, out property) || property.ValueKind != JsonValueKind.Number)
                throw new InvalidOperationException("Missing integer property: " + propertyName);

            return property.GetInt32();
        }

        private static double GetRequiredDouble(JsonElement element, string propertyName)
        {
            JsonElement property;
            if (!element.TryGetProperty(propertyName, out property) || property.ValueKind != JsonValueKind.Number)
                throw new InvalidOperationException("Missing number property: " + propertyName);

            return property.GetDouble();
        }

        private sealed class TradeDecision
        {
            public string Action { get; set; }

            public int Confidence { get; set; }

            public double StopLossPips { get; set; }

            public double TakeProfitPips { get; set; }

            public string Reasoning { get; set; }
        }
    }
}
