using Common.Helper;
using MtApi5;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Common.Entities
{
    public class Position
    {





        public int Index { get; set; }


        public DateTime Time { get; set; }
        /// <summary>
        /// 魔术吗
        /// </summary>
        public int Magic { get; set; }

        /// <summary>
        /// 唯一标识
        /// </summary>
        public long Identifier { get; set; }
        /// <summary>
        /// 手数
        /// </summary>
        public double Volume { get; set; }

        /// <summary>
        /// 开盘价
        /// </summary>
        public double PriceOpen { get; set; }

        /// <summary>
        /// 止损点数
        /// </summary>
        public long Sl { get; set; }

        /// <summary>
        /// 止盈点数
        /// </summary>
        public long Tp { get; set; }


        public double PriceCurrent { get; set; }



        /// <summary>
        /// 品种
        /// </summary>
        public string Symbol { get; set; }

        /// <summary>
        /// 订单类型
        /// </summary>

        public ENUM_POSITION_TYPE PostionType { get; set; }





        /// <summary>
        /// 注释
        /// </summary>
        public string Comment { get; set; }




        /// <summary>
        /// 
        /// </summary>
        public List<Position> Children { get; set; } = new List<Position>();


        /// <summary>
        /// 挂单
        /// </summary>
        public List<OrderInfo> GuaOrders { get; set; } = new List<OrderInfo> { };



        public string Key
        {
            get
            {
                return Symbol + "|" + PostionType.ToString();
            }
        }


        /// <summary>
        /// 被加仓点数
        /// </summary>
        public int AddPoint
        {
            get
            {
                try
                {
                    var point = Comment.Split(',').FirstOrDefault(x => x.Contains("point:"))?.Split(':')[1].StringToInt();
                    return point ?? 0;
                }
                catch (Exception)
                {
                    return 0;
                }
            }
        }



        /// <summary>
        /// 父子Id
        /// </summary>
        public long ParentId
        {
            get
            {

                try
                {
                    var from = Comment.Split(',').FirstOrDefault(x => x.Contains("from:"))?.Split(':')[1].StringToLong();
                    return from ?? 0l;
                }
                catch (Exception)
                {
                    return 0;
                }
            }
        }

        /// <summary>
        /// 校验是否存在
        /// </summary>
        /// <param name="mAddPoint"></param>
        /// <returns></returns>
        public bool Exists(long mAddPoint)
        {
            var exists = Children.Any(x => x.AddPoint == mAddPoint) || GuaOrders.Any(x => x.AddPoint == mAddPoint);
            return exists;
        }
    }
}