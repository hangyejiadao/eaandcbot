using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DoubleOilHedge
{
    public class HedgeStringConsts
    {

        public static string MainSymbolBuy()
        {

            return "/MainSymbolBuy";

        }
        public static string SlaveSymbolSell()
        {

            return "/SlaveSymbolSell";

        }
        public static bool StartWith(string src, string key)
        {
            return src.StartsWith(key);
        }
    }
}
