using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Helper {
    public static class UtilHelper { 
        /// <summary>
        /// 
        /// </summary>
        /// <param name="percent">百分比</param>
        /// <param name="account">账户</param>
        /// <returns></returns>
        public static double GetLot(int percent, double account) {
            double lot;
            account = Math.Floor(account);
            if (account < 100f) {
                account = 100f;
            }
            double mode = (account % 100f);
            if (mode > 0f) {
                account = account - mode;
            }
            lot = account / 100000f * percent;
            return lot;
        }


 
    }
}