using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Share.Model {
    public class KeyValueModel<Tkey, TValue> {
        public Tkey Key { get; set; }


        public TValue Value { get; set; }

    }
}
