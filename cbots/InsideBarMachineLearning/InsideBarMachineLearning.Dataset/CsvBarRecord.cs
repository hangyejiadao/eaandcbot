namespace InsideBarMachineLearning.Dataset
{
    /// <summary>定义处理后 H1 CSV 的固定字段。</summary>
    public sealed class CsvBarRecord
    {
        /// <summary>UTC 时间。</summary>
        public string TimeUtc { get; set; } = string.Empty;

        /// <summary>开盘价。</summary>
        public double Open { get; set; }

        /// <summary>最高价。</summary>
        public double High { get; set; }

        /// <summary>最低价。</summary>
        public double Low { get; set; }

        /// <summary>收盘价。</summary>
        public double Close { get; set; }

        /// <summary>点差，单位为 pip。</summary>
        public double SpreadPips { get; set; }
    }
}
