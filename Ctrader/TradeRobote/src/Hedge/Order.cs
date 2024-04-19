using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace Hedge
{
    public class Order
    {
      
        public string Ticket { get; set; }

        public DateTime OpenTime { get; set; }


        public string Type { get; set; }

        public string Size { get; set; }

        public string Item { get; set; }
        public double Price { get; set; }

        public string SL { get; set; }

        public string TP { get; set; }




        public DateTime CloseTime { get; set; }

        //<td>Price</td>
        //<td>Commission</td>
        //<td>Taxes</td>
        //<td>Swap</td>
        //<td>Profit</td>

        public double ClosePrice { get; set; }
     


        public double Commision { get; set; }
        public string Taxes { get; set; }


        public string Swap { get; set; }

        public double Profit { get; set; }


    }
}
