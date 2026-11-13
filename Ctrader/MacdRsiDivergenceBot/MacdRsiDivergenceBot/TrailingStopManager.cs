using System;
using System.Collections.Generic;
using cAlgo.API;

namespace cAlgo.Robots
{
    /// <summary>移动止损的一档：持仓盈利达到 TriggerPips 时，把止损移到「开仓价 ± LockPips」处。</summary>
    public struct TrailingTier
    {
        /// <summary>触发本档的盈利（点，Pips）。</summary>
        public double TriggerPips;

        /// <summary>本档的止损锁定位置（点，相对开仓价向盈利方向偏移；0 = 保本，负数 = 仍允许亏损但收窄）。</summary>
        public double LockPips;
    }

    /// <summary>
    /// 执行层·分档移动止损管理器：每个 tick 检查指定标签持仓的浮盈（点），
    /// 盈利达到第 N 档触发点时，把止损移动到第 N 档的锁定位置，依次类推（阶梯式，只上移不下移）。
    /// 约束：止损只向盈利方向移动、绝不后退；同一持仓同一档位只尝试修改一次，
    /// 避免逐 tick 重复修改与刷日志；目标止损与现价不足 1 点时本 tick 跳过、下一 tick 再试。
    /// </summary>
    public sealed class TrailingStopManager
    {
        private readonly List<TrailingTier> _tiers;
        private readonly Action<string> _log;
        // 每个持仓已处理到的最高档位（键 = 持仓 Id），防止同档重复修改
        private readonly Dictionary<long, int> _appliedTierByPositionId = new Dictionary<long, int>();

        /// <summary>构造管理器。</summary>
        /// <param name="tiers">档位列表，须已按 TriggerPips 升序且 LockPips 严格递增（由机器人启动时校验整理）。</param>
        /// <param name="log">日志输出回调（机器人的 Print）。</param>
        public TrailingStopManager(List<TrailingTier> tiers, Action<string> log)
        {
            _tiers = tiers;
            _log = log;
        }

        /// <summary>有效档位数量。</summary>
        public int TierCount
        {
            get { return _tiers.Count; }
        }

        /// <summary>逐 tick 更新：对每个符合标签与品种的持仓，按当前浮盈推进其止损档位。</summary>
        /// <param name="robot">机器人实例（提供持仓与品种行情）。</param>
        /// <param name="label">只管理该标签的持仓。</param>
        /// <param name="symbolName">只管理该品种的持仓。</param>
        public void Update(Robot robot, string label, string symbolName)
        {
            var symbol = robot.Symbol;
            var positions = robot.Positions.FindAll(label, symbolName);
            PruneClosedPositions(positions);

            foreach (var position in positions)
            {
                double profitPips = position.TradeType == TradeType.Buy
                    ? (symbol.Bid - position.EntryPrice) / symbol.PipSize
                    : (position.EntryPrice - symbol.Ask) / symbol.PipSize;

                int tierIndex = HighestTierReached(profitPips);
                if (tierIndex == 0)
                    continue;

                int applied;
                if (_appliedTierByPositionId.TryGetValue(position.Id, out applied) && applied >= tierIndex)
                    continue;

                double lockPips = _tiers[tierIndex - 1].LockPips;
                double target = position.TradeType == TradeType.Buy
                    ? position.EntryPrice + lockPips * symbol.PipSize
                    : position.EntryPrice - lockPips * symbol.PipSize;

                // 止损只前进不后退：目标不优于现有止损时直接记账跳过
                if (position.StopLoss.HasValue)
                {
                    bool notBetter = position.TradeType == TradeType.Buy
                        ? target <= position.StopLoss.Value
                        : target >= position.StopLoss.Value;
                    if (notBetter)
                    {
                        _appliedTierByPositionId[position.Id] = tierIndex;
                        continue;
                    }
                }

                // 目标与现价至少保持 1 点距离，太近必然被平台拒绝，本 tick 先跳过（不记账，下个 tick 再试）
                double distance = position.TradeType == TradeType.Buy ? symbol.Bid - target : target - symbol.Ask;
                if (distance < symbol.PipSize)
                    continue;

                _appliedTierByPositionId[position.Id] = tierIndex;
                var result = position.ModifyStopLossPrice(target);
                if (!result.IsSuccessful)
                {
                    _log(string.Format("移动止损失败：仓位 {0}，第 {1} 档，目标止损 {2}，错误 {3}。",
                        position.Id, tierIndex, target, result.Error));
                }
                else
                {
                    _log(string.Format("移动止损：仓位 {0} 盈利 {1:F1} 点达第 {2} 档，止损移到 {3}（锁定 {4} 点）。",
                        position.Id, profitPips, tierIndex, target, lockPips));
                }
            }
        }

        /// <summary>计算当前浮盈达到的最高档位序号（1 起）；未达任何档返回 0。</summary>
        /// <param name="profitPips">当前浮盈（点）。</param>
        /// <returns>最高已达档位序号。</returns>
        private int HighestTierReached(double profitPips)
        {
            int reached = 0;
            for (int i = 0; i < _tiers.Count; i++)
            {
                if (profitPips >= _tiers[i].TriggerPips)
                    reached = i + 1;
                else
                    break;
            }
            return reached;
        }

        /// <summary>清理已平仓持仓的档位记录，避免字典长期膨胀。</summary>
        /// <param name="openPositions">当前仍未平仓的本标签持仓。</param>
        private void PruneClosedPositions(Position[] openPositions)
        {
            if (_appliedTierByPositionId.Count == 0)
                return;
            var openIds = new HashSet<long>();
            foreach (var position in openPositions)
                openIds.Add(position.Id);
            var stale = new List<long>();
            foreach (var id in _appliedTierByPositionId.Keys)
            {
                if (!openIds.Contains(id))
                    stale.Add(id);
            }
            foreach (var id in stale)
                _appliedTierByPositionId.Remove(id);
        }
    }
}
