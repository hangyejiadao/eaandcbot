using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.ComponentModel;
using Common.Share.Model;
namespace Common.Helper
{
    public static class EnumHelper
    {
        public static IList<KeyValueModel<string, int>> ConverEnumToKeyValue(Type type)
        {

            var values = Enum.GetValues(type);
            var datas = new List<KeyValueModel<string, int>>();
            foreach (Enum enumValue in values)
            {
                var value = Convert.ToInt16(enumValue);
                var tmp = new KeyValueModel<string, int>()
                {
                    Key = enumValue.GetDescription(),
                    Value = value
                };
                datas.Add(tmp);
            }
            return datas;
        }
        public static Dictionary<string, int> ConverEnumToDic(Type type)
        {

            var values = Enum.GetValues(type);
            var datas = new Dictionary<string, int>();
            foreach (Enum enumValue in values)
            {
                var value = Convert.ToInt16(enumValue);
                var key = enumValue.GetDescription();
                if (!datas.ContainsKey(key))
                    datas.Add(key, value);
            }
            return datas;
        }
        public static IList<KeyValuePair<string, string>> ConverEnumToKeyPair(Type type)
        {

            var values = Enum.GetValues(type);
            var datas = new List<KeyValuePair<string, string>>();
            foreach (Enum enumValue in values)
            {
                var value = Convert.ToUInt64(enumValue);
                var tmp = new KeyValuePair<string, string>(value.ToString(), enumValue.GetDescription());
                datas.Add(tmp);
            }
            return datas;
        }

        /// <summary>
        /// 扩展方法，获得枚举的Description
        /// </summary>
        /// <param name="value">枚举值</param>
        /// <param name="nameInstead">当枚举值没有定义DescriptionAttribute，是否使用枚举名代替，默认是使用</param>
        /// <returns>枚举的Description</returns>
        public static string GetDescription(this Enum value, Boolean nameInstead = true)
        {
            Type type = value.GetType();
            string name = Enum.GetName(type, value);
            if (name == null)
            {
                return null;
            }

            FieldInfo field = type.GetField(name);
            DescriptionAttribute attribute = Attribute.GetCustomAttribute(field, typeof(DescriptionAttribute)) as DescriptionAttribute;

            if (attribute == null && nameInstead == true)
            {
                return name;
            }
            return attribute == null ? null : attribute.Description;
        }



        public static T StringToEnum<T>(this string txt) where T : struct
        {
            Enum.TryParse(txt, out T result);
            return result;
        }

        public static bool StringToInt(this string txt, out int result)
        {
            bool d = int.TryParse(txt, out result);
            return d;
        }

    }








}
