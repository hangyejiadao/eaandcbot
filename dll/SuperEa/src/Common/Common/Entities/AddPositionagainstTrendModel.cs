using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Entities {
    public class AddPositionagainstTrendModel {
        public int AddPositionInterval { get; set; } = 600;

        public int AddPositionCount { get; set; } = 1;


        public bool IsActive { get; set; } = false;
    }
}
