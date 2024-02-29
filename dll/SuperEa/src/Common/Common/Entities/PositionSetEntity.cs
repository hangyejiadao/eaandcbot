namespace Common.Entities
{
    public class PositionSetEntity
    {
        /// <summary>
        /// 是否固定仓位
        /// </summary>
        public bool IsFixedPosition { get; set; }

        /// <summary>
        /// 是否百分比仓位
        /// </summary>
        public bool IsPercentage { get; set; } = true;

        /// <summary>
        /// 固定仓位值
        /// </summary>
        public double FixedPositionValue { get; set; }
        /// <summary>
        /// 百分比仓位值
        /// </summary>
        public int PercentageValue { get; set; } = 10;
    }
}
