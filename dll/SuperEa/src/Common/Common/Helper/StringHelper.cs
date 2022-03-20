using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Helper
{
    public static class StringHelper
    {

        public static int StringToInt(this string txt)
        {
            int.TryParse(txt, out int result);
            return result;
        }


        public static bool IsNullOrWhiteSpace(this string txt)
        {
            var res = string.IsNullOrWhiteSpace(txt);
            return res;
        }

    }
}
