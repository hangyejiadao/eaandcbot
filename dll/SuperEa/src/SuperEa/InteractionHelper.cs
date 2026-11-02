using Common;
using Common.Entities;
using Common.Helper;

using MtApi5;

using Newtonsoft.Json;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SuperEa
{
    public static class InteractionHelper
    {
        public static AutoDialog mAutoDialog = new AutoDialog();
        public static OpenOrderDialog mOpenOrderDialog = new OpenOrderDialog();
        private static string mSymbol;
        private static int Port;
        private static LogHelper Log;
        private static PositionHelper mPositionHelper = new PositionHelper();
        public static bool IsBackTest = false;
        public static string RunAutoDialog(int mPort)
        {
            var tmpath = AppDomain.CurrentDomain.BaseDirectory;
            try
            {

                Thread thread = new Thread(() =>
                {
                    //设置应用程序处理异常方式：ThreadException处理

                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                    //处理UI线程异常
                    Application.ThreadException += new System.Threading.ThreadExceptionEventHandler(Application_ThreadException);
                    //处理非UI线程异常
                    AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(CurrentDomain_UnhandledException);
                    #region 应用程序的主入口点 
                    SetLogHelper();
                    //设置默认数据  
                    SetInitJson();
                    // 面板显示的端口就是 EA 传入的 WebSocket 监听端口；旧逻辑会试探端口占用并顺延一位，
                    // 自从 WebSocket 服务占用 5556 后面板总显示 5557，容易误导，故直接显示真实端口。
                    Port = mPort;
                    mAutoDialog.SetPortText(Port);
                    //MessageBox.Show(Port.ToString());
                    if (Log != null)
                    {
                        mPositionHelper.SetLogHelper(Log);
                    }
                    Application.Run(mAutoDialog);

                    #endregion
                });

                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                return String.Empty;
            }
            catch (Exception ex)
            {
                var error = JsonConvert.SerializeObject(ex);
                string str = GetExceptionMsg(ex, string.Empty);
                Log.Error(str);
                MessageBox.Show(str, "系统错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return error;
            }
        }


        public static void SetIsBackTest(bool isbacktest)
        {
            IsBackTest = isbacktest;

        }


        public static void SetInitJson()
        {
            var path = AppDomain.CurrentDomain.BaseDirectory + StringConsts.SuperEa;
            var file = new FileInfo(path);
            var existsDire = file.Directory.Exists;
            if (existsDire)
            {
                var configfile = file.DirectoryName + string.Format(StringConsts.Config, mSymbol); ;
                if (new FileInfo(configfile).Exists)
                {
                    try
                    {
                        var content = File.ReadAllText(configfile);
                        var da = JsonConvert.DeserializeObject<StrategySummary>(content);
                        if (da != null)
                        {
                            mAutoDialog.SetDefaultJson(da);
                        }
                    }
                    catch (Exception ex)
                    {

                        Log.Error(ex.ToString());
                    }
                }
            }
            else
            {
                var da = new StrategySummary();
                mAutoDialog.SetDefaultJson(da);
            }
        }

        public static string GetData()
        {
            return JsonConvert.SerializeObject(mAutoDialog.StrategySummary);
        }

        public static void SaveDefault()
        {
            var path = AppDomain.CurrentDomain.BaseDirectory + StringConsts.SuperEa;
            var existsDire = Directory.Exists(path);
            if (!existsDire)
            {
                Directory.CreateDirectory(path);
                existsDire = Directory.Exists(path);
            }
            if (existsDire)
            {
                var configfile = path + string.Format(StringConsts.Config, mSymbol);
                Log.Warn("默认路径" + configfile);
                var content = JsonConvert.SerializeObject(mAutoDialog.StrategySummary);
                File.WriteAllText(configfile, content);
            }
        }


        public static void SetSymbol(string symbol)
        {
            mSymbol = symbol;
            mAutoDialog.SetSymbol(symbol);
        }


        public static int GetPort()
        {
            return Port;
        }


        /// <summary>
        /// 
        /// </summary>
        public static void ShowDialog()
        {
            mAutoDialog.Show();
        }


        /// <summary>
        /// 
        /// </summary>
        public static void HideDialog()
        {
            mAutoDialog.Hide();
        }

        public static void Exit()
        {
            mAutoDialog.Dispose();
            Application.Exit();
        }


        public static void Remove()
        {
            mAutoDialog.Dispose();
        }




        public static void SetPosition(Position _datas)
        {
            mPositionHelper.AddPosition(_datas);
        }

        public static LogHelper GetLog()
        {
            if (Log != null)
            {
                return Log;
            }
            else
            {
                return null;
            }
        }


        /// <summary>
        /// Get event
        /// </summary>
        /// <param name="event_n">Number of event</param>
        /// <param name="el_name">element name</param>
        /// <param name="id">Event type</param>
        /// <param name="lparam">long value</param>
        /// <param name="dparam">double value</param>
        /// <param name="sparam">string value</param>
        public static void GetEvent(ref string el_name, ref int id, ref long lparam, ref double dparam, ref string sparam)
        {
            var e = GuiEventSys.events.Dequeue();
            el_name = e.el_name;
            id = (int)e.id;
            lparam = e.lparam;
            dparam = e.dparam;
            sparam = e.sparam;
        }




        public static void SetLogHelper()
        {
            var path = AppDomain.CurrentDomain.BaseDirectory + StringConsts.Libraries;

            var dir = new DirectoryInfo(path);
            var configpath = dir.FullName;
            try
            {
                Log = new LogHelper(configpath, typeof(InteractionHelper));

                Log.Warn("日志系统配置成功");
            }
            catch (Exception ex)
            {
                MessageBox.Show("日志文件配置失败");
                throw new Exception("日志配置文件缺失:" + ex.ToString());

            }
        }


        public static string Test()
        {
            return "dddddd";
        }



        public static void Application_ThreadException(object sender, System.Threading.ThreadExceptionEventArgs e)
        {
            string str = GetExceptionMsg(e.Exception, e.ToString());
            MessageBox.Show(str, "系统错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Log.Error(str);
        }

        public static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            string str = GetExceptionMsg(e.ExceptionObject as Exception, e.ToString());
            MessageBox.Show(str, "系统错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Log.Error(str);
        }

        /// <summary>
        /// 生成自定义异常消息
        /// </summary>
        /// <param name="ex">异常对象</param>
        /// <param name="backStr">备用异常消息：当ex为null时有效</param>
        /// <returns>异常字符串文本</returns>
        static string GetExceptionMsg(Exception ex, string backStr)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("****************************异常文本****************************");
            sb.AppendLine("【出现时间】：" + DateTime.Now.ToString());
            if (ex != null)
            {
                sb.AppendLine("【异常类型】：" + ex.GetType().Name);
                sb.AppendLine("【异常信息】：" + ex.Message);
                sb.AppendLine("【堆栈调用】：" + ex.StackTrace);
            }
            else
            {
                sb.AppendLine("【未处理异常】：" + backStr);
            }
            sb.AppendLine("***************************************************************");
            return sb.ToString();
        }


        /// <summary>
        /// 获取Count
        /// </summary>
        /// <returns></returns>
        public static int GetEventCount()
        {
            int num = GuiEventSys.GetCount();
            return num;
        }

        public static void CancleOpenOrder()
        {

        }


        public static void SetAskBidPrice(double ask, double bid, double balance, double profit)
        {
            if (mAutoDialog.IsHandleCreated)
            {
                mAutoDialog.SetAskBidPrice(ask, bid, balance, profit);
            }
        }


        /// <summary>
        /// 面板命令队列：画线下单等面板不再经 NetMQ 网络回环发命令，
        /// 改为把命令排进本队列，由 EA 轮询取走执行后回填响应。
        /// </summary>
        private static readonly ConcurrentQueue<KeyValuePair<long, string>> PanelRequests = new ConcurrentQueue<KeyValuePair<long, string>>();

        /// <summary>面板命令的响应回调表，键为命令序号；EA 回填响应时按序号取出回调并移除。</summary>
        private static readonly ConcurrentDictionary<long, Action<string>> PanelCallbacks = new ConcurrentDictionary<long, Action<string>>();

        /// <summary>面板命令的递增序号发生器。</summary>
        private static long panelRequestSequence;

        /// <summary>
        /// 面板向 EA 发起一次命令请求：命令排入队列等待 EA 轮询执行，响应到达后经回调返回。
        /// </summary>
        /// <param name="path">历史参数（原 NetMQ 回环地址），现已忽略，保留签名兼容既有调用方。</param>
        /// <param name="api">命令文本（路径加查询字符串），与 EA 的命令分发约定一致。</param>
        /// <param name="action">响应回调；EA 执行完成后以响应文本调用。</param>
        /// <returns>命令入队完成即结束的任务。</returns>
        public static async Task Request(string path, string api, Action<string> action)
        {
            await Task.Run(() =>
            {
                long id = Interlocked.Increment(ref panelRequestSequence);
                if (action != null)
                {
                    PanelCallbacks[id] = action;
                }
                PanelRequests.Enqueue(new KeyValuePair<long, string>(id, api));
            });
        }

        /// <summary>
        /// 供 EA 轮询取走一条待执行的面板命令。
        /// </summary>
        /// <param name="framed">取到时输出「序号 + 换行 + 命令文本」；队列为空时为空字符串。</param>
        /// <returns>取到一条命令时为 true，否则为 false。</returns>
        public static bool TryTakePanelRequest(out string framed)
        {
            KeyValuePair<long, string> item;
            if (PanelRequests.TryDequeue(out item))
            {
                framed = item.Key + "\n" + item.Value;
                return true;
            }
            framed = "";
            return false;
        }

        /// <summary>
        /// EA 执行完面板命令后回填响应，触发对应的面板回调。
        /// </summary>
        /// <param name="framed">「序号 + 换行 + 响应文本」，序号与取走时一致。</param>
        public static void CompletePanelRequest(string framed)
        {
            if (string.IsNullOrEmpty(framed))
            {
                return;
            }
            int separator = framed.IndexOf('\n');
            if (separator < 0)
            {
                return;
            }
            long id;
            if (!long.TryParse(framed.Substring(0, separator), out id))
            {
                return;
            }
            string response = framed.Substring(separator + 1);
            Action<string> callback;
            if (PanelCallbacks.TryRemove(id, out callback) && callback != null)
            {
                Log.Error($"panel api res:{response}");
                callback(response);
            }
        }




        public static void AddPosition(
                    int Index,
                    string Time,
                    int Magic,
                    long Identifier,
                    double Volume,
                    double PriceOpen,
                    long Sl,
                    long Tp,
                    double PriceCurrent,
                    string Symbol,
                    int PostionType,
                    string Comment
            )
        {
            var pos = new Position()
            {
                Index = Index,
                Sl = Sl,
                Identifier = Identifier,
                Comment = Comment,
                Magic = Magic,
                PostionType = (ENUM_POSITION_TYPE)PostionType,
                PriceCurrent = PriceCurrent,
                PriceOpen = PriceOpen,
                Symbol = Symbol,
                Time = Time.StringToTime(),
                Tp = Tp,
                Volume = Volume
            };
            mPositionHelper.AddPosition(pos);
        }
        public static void AddSymbol(string key, string sumLot, double ask, double bid, double point)
        {
            mPositionHelper.AddSymbol(key, sumLot, ask, bid, point);
        }
        public static void Clear()
        {
            mPositionHelper.Clear();
        }


        public static string SetTpOrSl()
        {
            var res = mPositionHelper.SetTpOrSl();
            return res;
        }



        public static void DisableStrategy(long id)
        {
            mAutoDialog.Disable(id);
        }


        public static string AddPositonExecute(int maxPositionSumPercent, double Account)
        {
            var mAccount = new AccoutInfo()
            {
                Account = Account,
            };
            var json = mPositionHelper.AddPositonExecute(mAutoDialog.StrategySummary, maxPositionSumPercent, mAccount);
            return json;

        }

        public static void AddOrder(
         long Id,
         int OrderType,
         string OrderComment,
         double OpenPrice,
         double Tp,
         double Sl,
         double Volume,
         string Symbol
          )
        {
            var or = new OrderInfo()
            {
                Id = Id,
                OrderType = (ENUM_ORDER_TYPE)OrderType,
                OrderComment = OrderComment,
                OpenPrice = OpenPrice,
                Tp = Tp,
                Volume = Volume,
                Symbol = Symbol,
                Sl = Sl

            };
            mPositionHelper.AddOrder(or);
        }
        public static string RunOpenDialog(string mUrl, int mPort)
        {
            var tmpath = AppDomain.CurrentDomain.BaseDirectory;
            try
            {
                Port = mPort;
                Thread thread = new Thread(() =>
                {
                    //设置应用程序处理异常方式：ThreadException处理

                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                    //处理UI线程异常
                    Application.ThreadException += new System.Threading.ThreadExceptionEventHandler(Application_ThreadException);
                    //处理非UI线程异常
                    AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(CurrentDomain_UnhandledException);
                    #region 应用程序的主入口点 
                    SetLogHelper();
                    //设置默认数据  
                    SetInitJson();
                    //MessageBox.Show(Port.ToString());
                    if (Log != null)
                    {
                        mPositionHelper.SetLogHelper(Log);
                    }
                    Application.Run(mOpenOrderDialog);

                    #endregion
                });

                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                return String.Empty;
            }
            catch (Exception ex)
            {
                var error = JsonConvert.SerializeObject(ex);
                string str = GetExceptionMsg(ex, string.Empty);
                Log.Error(str);
                MessageBox.Show(str, "系统错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return error;
            }
        }



    }





}
