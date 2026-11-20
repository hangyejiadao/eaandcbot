namespace InsideBarMachineLearning.Core.Domain
{
    /// <summary>表示由一根母线和第一根严格孕线组成的唯一孕线事件。</summary>
    public sealed class InsideBarPattern
    {
        /// <summary>创建孕线事件。</summary>
        /// <param name="motherBar">事件的原始母线。</param>
        /// <param name="firstInsideBar">事件的第一根严格孕线。</param>
        /// <param name="identity">事件唯一标识。</param>
        internal InsideBarPattern(CandleSnapshot motherBar, CandleSnapshot firstInsideBar, string identity)
        {
            MotherBar = motherBar;
            FirstInsideBar = firstInsideBar;
            Identity = identity;
        }

        /// <summary>事件存续期间保持不变的原始母线。</summary>
        public CandleSnapshot MotherBar { get; }

        /// <summary>首次触发事件创建的严格孕线。</summary>
        public CandleSnapshot FirstInsideBar { get; }

        /// <summary>用于防止重复事件和重复交易的唯一标识。</summary>
        public string Identity { get; }
    }
}
