using System.ComponentModel;
using System.Reflection;

namespace Algrithms {
    public static class EnumHelper {
        public static IList<EnumModel> GetDesc(Type enumType) {
            if (enumType == null) {
                return new List<EnumModel>();
            }
            if (!enumType.IsEnum) {
                return new List<EnumModel>();
            }
            var ps = enumType.GetFields().ToList();
            var datas = new List<EnumModel>();

            foreach (var p in ps) {
                var attr = p.GetCustomAttribute<DescriptionAttribute>();
                if (attr != null) {
                    var _value = Enum.Parse(enumType, p.Name);
                    datas.Add(new EnumModel() {
                        Desc = attr.Description,
                        Value = (int)_value
                    });
                }
            }
            return datas;
        }
    }

    public class EnumModel {
        public int? Value { get; set; }


        public string Desc { get; set; }
    }
}
