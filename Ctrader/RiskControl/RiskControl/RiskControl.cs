using System;
using System.Linq;

using cAlgo.API;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class RiskKillSwitch17 : Robot
    {
     
         

        

        private double _basePrincipal;
     

        protected override void OnStart()
        {
            // 本金 = max(账户当前余额, 最低本金)
            _basePrincipal = Math.Max(Account.Balance ,100);

            Timer.Start(TimeSpan.FromSeconds(Math.Max(1, 1)));

            Print("RiskKillSwitch17 started. Base Principal = {0:F2} {1}, Drawdown% = {2}%",
                  _basePrincipal, Account.Currency, 17);
        }

        protected override void OnTimer()
        { 
            // 浮亏：当 Equity < Balance 时才有正的亏损额
            var floatingLoss = Math.Max(0.0, Account.Balance - Account.Equity);
            var threshold = _basePrincipal * (17 / 100.0);

            // 达到或超过 17% 就触发
            if (floatingLoss >= threshold)
            {
                 
                Print("Drawdown triggered: floatingLoss={0:F2} >= threshold={1:F2}. Start liquidating...", floatingLoss, threshold);
                Liquidate();
                Print("Liquidation done. cBot will keep running but won't retrigger in this session.");
            }
        }

        private void Liquidate()
        {
            // 1) 可选取消所有挂单
            
            {
                foreach (var po in PendingOrders.ToArray())
                {
                    try
                    {
                        CancelPendingOrder(po);
                    }
                    catch (Exception ex)
                    {
                        Print("Cancel pending order {0} failed: {1}", po.Id, ex.Message);
                    }
                }
            }

            // 2) 平所有持仓（或仅平本 cBot 的持仓）
            foreach (var pos in Positions.ToArray())
            { 

                try
                {
                    var result = ClosePosition(pos);
                    if (!result.IsSuccessful)
                        Print("Close position {0} failed: {1}", pos.Id, result.Error);
                }
                catch (Exception ex)
                {
                    Print("Exception closing position {0}: {1}", pos.Id, ex.Message);
                }
            }
        }

        protected override void OnStop()
        {
            Timer.Stop();
        }
    }
}
