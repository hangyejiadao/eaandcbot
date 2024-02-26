using System.Collections.Generic;

namespace Common.Entities
{
    public class AddPositionResult
    {
        /// <summary>
        /// 索引
        /// </summary>
        public int Index { get; set; }

        /// <summary>
        /// 标识
        /// </summary>
        public long Identity { get; set; }



        /// <summary>
        /// 加仓点数
        /// </summary>
        public List<long> AddPositionPoints { get; set; } = new List<long>();


        /// <summary>
        /// 手数
        /// </summary>
        public double Volume { get; set; }
    }
}
