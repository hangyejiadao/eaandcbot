using System;

namespace Common.Helper
{
    public static class StringHelper
    {

        public static int StringToInt(this string txt)
        {
            int.TryParse(txt, out int result);
            return result;
        }

        public static float StringTofloat(this string txt)
        {
            float.TryParse(txt, out var result);
            return result;
        }
        public static bool IsNullOrWhiteSpace(this string txt)
        {
            var res = string.IsNullOrWhiteSpace(txt);
            return res;
        }


        public static double StringToDouble(this string txt)
        {
            double.TryParse(txt, out double result);
            return result;
        }



        public static long StringToLong(this string str)
        {
            long.TryParse(str, out long result);
            return result;
        }

        public static DateTime StringToTime(this string str)
        {
            DateTime.TryParse(str, out DateTime result);
            return result;
        }
    }
}
