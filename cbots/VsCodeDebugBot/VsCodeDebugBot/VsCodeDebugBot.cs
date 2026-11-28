using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using cAlgo.API;
using cAlgo.API.Indicators;

namespace cAlgo
{
    /// <summary>
    /// 用于 VS Code 附加调试的最小 RSI 示例 cBot，启动时自动同步 PID 到 launch.json 并等待 VS Code 附加。
    /// </summary>
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess, AddIndicators = true)]
    public class VsCodeDebugBot : Robot
    {
        private const string VsCodeAttachConfigName = "cTrader: 附加到 VsCodeDebugBot (自动同步 PID)";

        /// <summary>
        /// 每次下单交易手数，单位为手，最小 0.01 手。
        /// </summary>
        [Parameter("交易手数(手)", Group = "交易量", DefaultValue = 1, MinValue = 0.01, Step = 0.01)]
        public double Quantity { get; set; }

        /// <summary>
        /// 计算 RSI 指标所使用的 K 线价格序列。
        /// </summary>
        [Parameter("价格源", Group = "RSI 指标")]
        public DataSeries Source { get; set; }

        /// <summary>
        /// RSI 指标的计算周期，单位为 K 线根数。
        /// </summary>
        [Parameter("RSI 周期(根)", Group = "RSI 指标", DefaultValue = 14)]
        public int Periods { get; set; }

        /// <summary>
        /// 启动时若未附加 VS Code 调试器，是否一直循环等待直到调试器附加。
        /// </summary>
        [Parameter("等待调试器附加", Group = "调试", DefaultValue = true)]
        public bool WaitForDebugger { get; set; }

        /// <summary>
        /// 调试器附加成功后是否在 OnStart 内主动触发一次中断，便于从启动处开始单步调试。
        /// </summary>
        [Parameter("附加后立即中断", Group = "调试", DefaultValue = true)]
        public bool BreakOnAttach { get; set; }

        private RelativeStrengthIndex rsi;

        /// <summary>
        /// 启动 cBot 时同步当前进程 PID 到 VS Code 并等待调试器附加，随后初始化 RSI 指标实例。
        /// </summary>
        protected override void OnStart()
        {
            WaitForVsCodeDebugger();

            rsi = Indicators.RelativeStrengthIndex(Source, Periods);
        }

        /// <summary>
        /// 在 Debug 构建启动时自动同步 PID 到工作区 launch.json，未附加调试器时持续循环等待直到附加成功。
        /// </summary>
        private void WaitForVsCodeDebugger()
        {
#if DEBUG
            var pid = Environment.ProcessId;
            var syncedCount = SyncVsCodeLaunchPid(pid);

            if (syncedCount > 0)
            {
                Print("VsCodeDebugBot 已启动，PID={0}，已同步 {1} 份 VS Code launch.json。", pid, syncedCount);
            }
            else
            {
                Print("VsCodeDebugBot 已启动，PID={0}，未找到包含 \"{1}\" 的 launch.json，请手动选择进程附加。", pid, VsCodeAttachConfigName);
            }

            if (WaitForDebugger && !Debugger.IsAttached)
            {
                Print("未检测到调试器，正在持续等待 VS Code 附加（PID={0}）：请切到 VS Code 选择 \"{1}\" 后按 F5。", pid, VsCodeAttachConfigName);

                while (!Debugger.IsAttached)
                {
                    Thread.Sleep(200);
                }
            }

            if (Debugger.IsAttached)
            {
                Print("VS Code 调试器已附加，PID={0}。", pid);
                if (BreakOnAttach)
                {
                    Debugger.Break();
                }
            }
#endif
        }

        /// <summary>
        /// 向上查找工作区和子项目中的 .vscode/launch.json，并将指定附加配置的 processId 更新为当前进程 PID。
        /// </summary>
        /// <param name="pid">当前 cBot 宿主进程 algohost.exe 的进程编号。</param>
        /// <returns>成功更新的 launch.json 文件数量。</returns>
        private int SyncVsCodeLaunchPid(int pid)
        {
            var sourceDirectory = Path.GetDirectoryName(GetCurrentSourceFilePath());
            if (string.IsNullOrWhiteSpace(sourceDirectory))
            {
                return 0;
            }

            var pattern = "(\"name\"\\s*:\\s*\"" + Regex.Escape(VsCodeAttachConfigName) + "\"[^{}]*?\"processId\"\\s*:\\s*)(?:\"[^\"]*\"|\\d+)";
            var updatedCount = 0;
            var currentDir = new DirectoryInfo(sourceDirectory);

            for (var depth = 0; depth < 5 && currentDir != null; depth++, currentDir = currentDir.Parent)
            {
                var launchJsonPath = Path.Combine(currentDir.FullName, ".vscode", "launch.json");
                if (!System.IO.File.Exists(launchJsonPath))
                {
                    continue;
                }

                try
                {
                    var content = System.IO.File.ReadAllText(launchJsonPath, Encoding.UTF8);
                    if (!Regex.IsMatch(content, pattern))
                    {
                        continue;
                    }

                    var updatedContent = Regex.Replace(content, pattern, match => match.Groups[1].Value + pid);
                    if (!string.Equals(content, updatedContent, StringComparison.Ordinal))
                    {
                        System.IO.File.WriteAllText(launchJsonPath, updatedContent, new UTF8Encoding(false));
                    }

                    updatedCount++;
                }
                catch (Exception ex)
                {
                    Print("自动同步 launch.json PID 失败（{0}）：{1}", launchJsonPath, ex.Message);
                }
            }

            return updatedCount;
        }

        /// <summary>
        /// 返回编译期记录的当前源码文件完整路径，用于定位仓库及子项目的 .vscode/launch.json。
        /// </summary>
        /// <param name="sourceFilePath">由 C# 编译器自动填充的源文件路径。</param>
        /// <returns>当前源码文件的绝对路径。</returns>
        private static string GetCurrentSourceFilePath([CallerFilePath] string sourceFilePath = "")
        {
            return sourceFilePath;
        }

        /// <summary>
        /// 在每个报价 tick 检查 RSI 数值，低于 30 平空开多，高于 70 平多开空。
        /// </summary>
        protected override void OnTick()
        {
            if (rsi.Result.LastValue < 30)
            {
                Close(TradeType.Sell);
                Open(TradeType.Buy);
            }
            else if (rsi.Result.LastValue > 70)
            {
                Close(TradeType.Buy);
                Open(TradeType.Sell);
            }
        }

        /// <summary>
        /// 平掉当前品种上标签为 SampleRSI 且方向匹配的全部持仓。
        /// </summary>
        /// <param name="tradeType">待平仓的持仓方向（买入或卖出）。</param>
        private void Close(TradeType tradeType)
        {
            foreach (var position in Positions.FindAll("SampleRSI", SymbolName, tradeType))
                ClosePosition(position);
        }

        /// <summary>
        /// 当当前品种同标签同方向尚无持仓时，按配置手数发送市价单。
        /// </summary>
        /// <param name="tradeType">计划开仓的交易方向（买入或卖出）。</param>
        private void Open(TradeType tradeType)
        {
            var position = Positions.Find("SampleRSI", SymbolName, tradeType);
            var volumeInUnits = Symbol.QuantityToVolumeInUnits(Quantity);

            if (position == null)
                ExecuteMarketOrder(tradeType, SymbolName, volumeInUnits, "SampleRSI");
        }
    }
}