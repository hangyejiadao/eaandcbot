using Common.Entities;

using Helper;

namespace Common
{
    public static class StrategyHelper
    {

        public static double GetEveryOrderOrPositionLot(PositionSetEntity position, AccoutInfo mAccount)
        {
            if (position == null) { position = new PositionSetEntity(); }
            if (position.IsFixedPosition)
            {
                return position.FixedPositionValue;
            }
            else if (position.IsPercentage)
            {
                var lot = UtilHelper.GetLot(position.PercentageValue, mAccount.Account);
                return lot;
            }
            return 0;
        }
    }
}
