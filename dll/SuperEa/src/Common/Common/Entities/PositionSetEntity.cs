namespace Common.Entities
{
    public class PositionSetEntity
    {
        public bool IsFixedPosition { get; set; }


        public bool IsPercentage { get; set; } = true;


        public double FixedPositionValue { get; set; }
        public int PercentageValue { get; set; } = 1;
    }
}
