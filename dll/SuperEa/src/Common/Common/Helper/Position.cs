using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using MtApi5;

namespace Common.Helper {
    public class Position {

        public int Index { get; set; }


        public DateTime Time { get; set; }

        public int Magic { get; set; }


        public long Identifier { get; set; }

        public double Volume { get; set; }


        public double PriceOpen { get; set; }


        public double Sl { get; set; }


        public double Tp { get; set; }


        public double PriceCurrent { get; set; }


        public double Profit { get; set; }


        public string symbol { get; set; }


        public ENUM_POSITION_TYPE PostionType { get; set; }

    }
}
