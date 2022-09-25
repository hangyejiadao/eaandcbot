using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Entities {
    public class AddPositionAgainstTrendModel {
        /// <summary>
        /// 加仓间隔
        /// </summary>
        public int AddPositionInterval { get; set; } = 600;

        /// <summary>
        /// 最大加仓层数
        /// </summary>
        public int MaxAddPositionCount { get; set; } = 1;

        /// <summary>
        /// 开始点数
        /// </summary>
        public int StartPoint { get; set; } = 800;
        /// <summary>
        /// 是否激活
        /// </summary>
        public bool IsActive { get; set; } = false;
    }
}
