using System;

namespace MacdRsiCrossBot.Core
{
    /// <summary>
    /// 交易执行异常保护状态机，负责跟踪连续下单失败次数并维护新开仓锁定状态。
    /// </summary>
    public sealed class ExecutionGuard
    {
        /// <summary>
        /// 默认连续下单失败触发锁定的次数上限（单位：次）。
        /// </summary>
        public const int DefaultMaxConsecutiveFailures = 3;

        /// <summary>
        /// 初始化执行异常保护状态机。
        /// </summary>
        /// <param name="maxConsecutiveFailures">连续下单失败触发锁定的次数上限，必须大于等于 1。</param>
        public ExecutionGuard(int maxConsecutiveFailures = DefaultMaxConsecutiveFailures)
        {
            if (maxConsecutiveFailures < 1)
                throw new ArgumentOutOfRangeException(nameof(maxConsecutiveFailures), "连续失败锁定阈值必须大于等于 1。");

            MaxConsecutiveFailures = maxConsecutiveFailures;
        }

        /// <summary>
        /// 连续下单失败触发锁定的次数上限（单位：次）。
        /// </summary>
        public int MaxConsecutiveFailures { get; }

        /// <summary>
        /// 当前连续下单失败次数（单位：次）。
        /// </summary>
        public int ConsecutiveFailures { get; private set; }

        /// <summary>
        /// 当前是否已锁定新开仓。
        /// </summary>
        public bool IsLocked { get; private set; }

        /// <summary>
        /// 记录一次下单成功，并将连续失败计数清零。
        /// </summary>
        public void RecordSuccess()
        {
            ConsecutiveFailures = 0;
        }

        /// <summary>
        /// 记录一次下单失败，并在达到阈值时锁定新开仓。
        /// </summary>
        /// <returns>若本次失败触发了连续失败锁定则返回 true，否则返回 false。</returns>
        public bool RecordFailure()
        {
            ConsecutiveFailures++;
            if (ConsecutiveFailures >= MaxConsecutiveFailures)
            {
                IsLocked = true;
                return true;
            }

            return false;
        }

        /// <summary>
        /// 因严重交易错误立即锁定新开仓。
        /// </summary>
        public void Lock()
        {
            IsLocked = true;
        }

        /// <summary>
        /// 重置失败计数并解除锁定状态。
        /// </summary>
        public void Reset()
        {
            ConsecutiveFailures = 0;
            IsLocked = false;
        }
    }
}
