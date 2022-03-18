using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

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



        public static int GetCount() {
       
            return events.Count;
        }

        /// <summary>
        /// Get event
        /// </summary>
        /// <param name="event_n">Number of event</param>
        /// <param name="el_name">element name</param>
        /// <param name="id">Event type</param>
        /// <param name="lparam">long value</param>
        /// <param name="dparam">double value</param>
        /// <param name="sparam">string value</param>
        public static void GetEvent(ref string el_name, ref int id, ref long lparam, ref double dparam, ref string sparam) {
            GuiEvent e = events.Dequeue();
            el_name = e.el_name;
            id = (int)e.id;
            lparam = e.lparam;
            dparam = e.dparam;
            sparam = e.sparam;
        }


    }
}
