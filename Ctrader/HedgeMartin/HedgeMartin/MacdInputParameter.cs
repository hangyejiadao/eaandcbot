namespace HedgeMartin
{
    public class MacdInputParameter
    {
        public int ShortCycle { get; set; }

        public int LongCycle { get; set; }

        public int SignalPeriods { get; set; }

        public bool CloseOnReverse { get; set; }

        public double LotSize { get; set; }

        public double TakeProfitPips { get; set; }

        public double StopLossPips { get; set; }

        public string Label { get; set; } = "MacdStrategy";
    }
}
