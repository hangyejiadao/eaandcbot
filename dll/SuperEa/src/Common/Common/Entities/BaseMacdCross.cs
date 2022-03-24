using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using MtApi5;

namespace Common.Entities
{
    public class MacdCrossEnttiy : MacdBaseEntity
    {
        public bool IsActive { get; set; }
        public ENUM_TIMEFRAMES Time { get; set; }

       
    }
}
