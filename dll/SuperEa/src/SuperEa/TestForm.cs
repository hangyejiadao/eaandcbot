using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

using FlaUI.Core.AutomationElements;
using FlaUI.Core.Conditions;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using FlaUI.UIA3;

namespace SuperEa {
    public partial class TestForm : Form {
        public TestForm() {
            InitializeComponent();
        }

        private void buttonExt1_Click(object sender, EventArgs e) {
            Process[] processes = Process.GetProcessesByName("WeChat");
            if (processes.Count() != 1) {
                Console.WriteLine("微信未启动或启动多个微信");
            } else {
                //1.附加到微信进程 
                for (int i = 0; i < 10000; i++) {
                    using (var app = FlaUI.Core.Application.Attach(processes.First().Id)) {
                        using (var automation = new UIA3Automation()) {

                            //2.获取主界面
                            var mainWindow = app.GetMainWindow(automation);
                            Console.WriteLine("获取主界面");
                            //3.切换到通讯录
                            var elements = mainWindow.FindAll(FlaUI.Core.Definitions.TreeScope.Subtree, TrueCondition.Default);
                            var addressBook = mainWindow.FindFirstDescendant(cf => cf.ByName("通讯录"));
                            addressBook.DrawHighlight(System.Drawing.Color.Red);
                            Console.WriteLine("点击通讯录");
                            addressBook.Click();

                            //4.搜索
                            string target = "四人组";
                            var searchTextBox = mainWindow.FindFirstDescendant(cf => cf.ByName("搜索")).AsTextBox();
                            searchTextBox.Click();
                            Keyboard.Type(target);
                            Keyboard.Type(VirtualKeyShort.RETURN);

                            Console.WriteLine("搜索目标对象");

                            //5.切换到对话框
                            Thread.Sleep(500);

                            var searchList = mainWindow.FindFirstDescendant(cf => cf.ByName("搜索结果"));
                            if (searchList != null) {
                                var data = searchList.FindAllDescendants();
                                var searchItem = searchList.FindAllDescendants().FirstOrDefault(cf => cf.Name == target && cf.ControlType == FlaUI.Core.Definitions.ControlType.ListItem);
                                searchItem?.DrawHighlight(System.Drawing.Color.Red);
                                searchItem?.AsListBoxItem().Click();
                            } else {
                                Console.WriteLine("没有搜索到内容");
                                return;
                            }
                            Thread.Sleep(1000);
                            //6.输入文本
                            string sendMsg = "hello  this is a test " + DateTime.Now.ToString();
                            var msgInput = mainWindow.FindFirstDescendant(cf => cf.ByName("输入")).AsTextBox();
                            msgInput?.Click();

                            System.Windows.Forms.Clipboard.SetDataObject(sendMsg, true, 10, 1000);
                            Keyboard.TypeSimultaneously(new[] { VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_V });
                            var dat = mainWindow.FindAllChildren();
                            var sendBtn = mainWindow.FindFirstDescendant(cf => cf.ByName("发送(S)"));

                            //sendBtn?.DrawHighlight(System.Drawing.Color.Red);
                            //sendBtn?.Click();
                            Keyboard.Type(VirtualKeyShort.ENTER);

                        }
                    }
                } 
            }
        }
    }
}
