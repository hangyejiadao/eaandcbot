using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Entities {
    public class GuaModel {
        public double GuaStartPrice { get; set; }


        public double GuaLot { get; set; } = 0.01;


        public int GuaCount { get; set; } = 2;


        public int GuaInterval { get; set; } = 300;


        public int GuaTp { get; set; } = 1200;


        public int GuaSl { get; set; } = 1500;


    }
}
