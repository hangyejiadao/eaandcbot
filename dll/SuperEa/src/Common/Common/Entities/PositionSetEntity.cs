using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Entities
{
    public class PositionSetEntity
    {
        public bool IsFixedPosition { get; set; }


        public bool IsPercentage { get; set; }


        public double FixedPositionValue { get; set; } 
        public int PercentageValue { get; set; }
    }
}
