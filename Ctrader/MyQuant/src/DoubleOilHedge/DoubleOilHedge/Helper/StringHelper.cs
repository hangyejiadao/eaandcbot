namespace DoubleOilHedge.Helper {
    public static class StringHelper {

        public static int GetInt(this string str) {

            int.TryParse(str, out int result);
            return result;
        }


        public static long GetLong(this string str) {

            long.TryParse(str, out var result);
            return result;
        }


        public static float GetFloat(this string str) {

            float.TryParse(str, out var result);
            return result;
        }
        public static double GetDouble(this string str) {

            double.TryParse(str, out var result);
            return result;
        }

    }
}
