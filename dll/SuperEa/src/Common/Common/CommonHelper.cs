using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common
{
    public static class CommonHelper
    {

        public static void CopyFiles()
        {
            var path = AppDomain.CurrentDomain.BaseDirectory + "//MQL5//Libraries";
            var files = new DirectoryInfo(path).GetFiles();
            var Testpath = AppDomain.CurrentDomain.BaseDirectory + "//Tester";
            GetSubDirectory(Testpath, (desdir) =>
            {
                var DesDirfiles = new DirectoryInfo(desdir).GetFiles();
                foreach (var item in DesDirfiles)
                {
                    File.Delete(item.FullName);
                }
                foreach (var item in files)
                {
                    File.Copy(item.FullName, desdir + "//" + item.Name);
                }

            });
        }


        public static void GetSubDirectory(string path, Action<string> action)
        {
            var dirinfo = new DirectoryInfo(path);
            if (dirinfo.Exists)
            {
                var dires = dirinfo.GetDirectories();
                foreach (var item in dires)
                {
                    if (item.Name == "Libraries")
                    {
                        action.Invoke(item.FullName);
                    }
                    GetSubDirectory(item.FullName, action);
                }
            }
        }
    }
}
