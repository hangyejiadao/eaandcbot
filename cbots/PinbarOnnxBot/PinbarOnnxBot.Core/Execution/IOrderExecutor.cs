namespace PinbarOnnxBot.Core.Execution
{
    /// <summary>定义策略意图与 cTrader 交易 API 之间的执行边界。</summary>
    public interface IOrderExecutor<in TOrder, out TResult>
    {
        /// <summary>执行已通过风控且包含硬止损的订单意图。</summary>
        /// <param name="order">不可缺少止损、目标、标签和品种的订单意图。</param>
        /// <returns>包含平台成功或拒绝信息的执行结果。</returns>
        TResult Execute(TOrder order);
    }
}
