using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Common.Share.Model;

namespace Common {
    public static class GuiEventSys {
        public static Queue<GuiEvent> events = new Queue<GuiEvent>();


        public static void Equeue(GuiEvent ve) {
            events.Enqueue(ve);
        }




        public static GuiEvent Dqueue() {
            if (events.Count > 0) {
                var tem = events.Dequeue();
                return tem;
            } else return null; 
        }






    }
}
