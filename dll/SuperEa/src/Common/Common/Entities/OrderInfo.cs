using Common.Helper;
using MtApi5;
using System;
using System.Linq;

namespace Common.Entities
{
    public struct OrderInfo
    {
        /// <summary>
        /// Id
        /// </summary>
        public long Id { get; set; }
        /// <summary>
        /// 类型
        /// </summary>
        public ENUM_ORDER_TYPE OrderType { get; set; }

        /// <summary>
        /// 注释
        /// </summary>
        public string OrderComment { get; set; }


        /// <summary>
        /// 挂单价格
        /// </summary>
        public double OpenPrice { get; set; }


        public double Tp { get; set; }


        public double Sl { get; set; }

        /// <summary>
        /// 被加仓点数
        /// </summary>
        public int AddPoint
        {
            get
            {
                //Price from
                try
                {
                    string[] comments = OrderComment.Split(',');
                    int Point = comments[1].Split(':')[1].StringToInt();
                    return Point;
                }
                catch (Exception)
                {

                    return 0;
                }

            }
        }
        /// <summary>
        /// 手数
        /// </summary>
        public double Volume { get; set; }
        public string Symbol { get; set; }
        public long ParentId
        {
            get
            {
                var from = OrderComment.Split(',').FirstOrDefault(x => x.Contains("from:"))?.Split(':')[1].StringToLong();
                return from ?? 0l;
            }
        }
    }
}
