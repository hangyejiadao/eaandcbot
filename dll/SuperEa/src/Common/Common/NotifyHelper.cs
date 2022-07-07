//using System;
//using System.Diagnostics;
//using System.Linq;
//using System.Runtime.InteropServices;
//using System.Threading;

//using FlaUI.Core.AutomationElements;
//using FlaUI.Core.Conditions;
//using FlaUI.Core.Input;
//using FlaUI.Core.WindowsAPI;
//using FlaUI.UIA3;

//namespace Common {
//    public static class NotifyHelper {


//        [DllImport("User32")]
//        public static extern bool OpenClipboard(IntPtr hWndNewOwner);

//        [DllImport("User32")]
//        public static extern bool CloseClipboard();

//        [DllImport("User32")]
//        public static extern bool EmptyClipboard();

//        [DllImport("User32")]
//        public static extern bool IsClipboardFormatAvailable(int format);

//        [DllImport("User32")]
//        public static extern IntPtr GetClipboardData(int uFormat);

//        [DllImport("User32", CharSet = CharSet.Unicode)]
//        public static extern IntPtr SetClipboardData(int uFormat, IntPtr hMem);

//        public static void Notify(string target, string message) {

//            Process[] processes = Process.GetProcessesByName("WeChat");
//            if (processes.Count() != 1) {
//                Console.WriteLine("微信未启动或启动多个微信");
//            } else {
//                //1.附加到微信进程 
//                //for (int i = 0; i < 10000; i++) {
//                using (var app = FlaUI.Core.Application.Attach(processes.First().Id)) {
//                    using (var automation = new UIA3Automation()) {

//                        //2.获取主界面
//                        var mainWindow = app.GetMainWindow(automation);
//                        Console.WriteLine("获取主界面");
//                        //3.切换到通讯录
//                        var elements = mainWindow.FindAll(FlaUI.Core.Definitions.TreeScope.Subtree, TrueCondition.Default);
//                        var addressBook = mainWindow.FindFirstDescendant(cf => cf.ByName("通讯录"));
//                        addressBook.DrawHighlight(System.Drawing.Color.Red);
//                        Console.WriteLine("点击通讯录");
//                        addressBook.Click();

//                        //4.搜索 
//                        var searchTextBox = mainWindow.FindFirstDescendant(cf => cf.ByName("搜索")).AsTextBox();
//                        searchTextBox.Click();
//                        Keyboard.Type(target);
//                        Keyboard.Type(VirtualKeyShort.RETURN);

//                        Console.WriteLine("搜索目标对象");

//                        //5.切换到对话框
//                        Thread.Sleep(500);

//                        var searchList = mainWindow.FindFirstDescendant(cf => cf.ByName("搜索结果"));
//                        if (searchList != null) {
//                            var data = searchList.FindAllDescendants();
//                            var searchItem = searchList.FindAllDescendants().FirstOrDefault(cf => cf.Name == target && cf.ControlType == FlaUI.Core.Definitions.ControlType.ListItem);
//                            searchItem?.DrawHighlight(System.Drawing.Color.Red);
//                            searchItem?.AsListBoxItem().Click();
//                        } else {
//                            Console.WriteLine("没有搜索到内容");
//                            return;
//                        }
//                        Thread.Sleep(1000);
//                        //6.输入文本
//                        string sendMsg = message + DateTime.Now.ToString();
//                        var msgInput = mainWindow.FindFirstDescendant(cf => cf.ByName("输入")).AsTextBox();
//                        msgInput?.Click();


//                        SetText(sendMsg);
//                        Keyboard.TypeSimultaneously(new[] { VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_V });
//                        var dat = mainWindow.FindAllChildren();
//                        var sendBtn = mainWindow.FindFirstDescendant(cf => cf.ByName("发送(S)"));
//                        //sendBtn?.DrawHighlight(System.Drawing.Color.Red);
//                        //sendBtn?.Click();
//                        Keyboard.Type(VirtualKeyShort.ENTER);

//                    }
//                }
//            }
//        }
//        //} 
//        /// <summary>
//        /// 向剪贴板中添加文本
//        /// </summary>
//        /// <param name="text">文本</param>
//        public static void SetText(string text) {
//            if (!OpenClipboard(IntPtr.Zero)) {
//                SetText(text);
//                return;
//            }
//            EmptyClipboard();
//            SetClipboardData(13, Marshal.StringToHGlobalUni(text));
//            CloseClipboard();
//        }



//        public static string Test() {
//            return "asdfasdf";
//        }
//    }
//}
