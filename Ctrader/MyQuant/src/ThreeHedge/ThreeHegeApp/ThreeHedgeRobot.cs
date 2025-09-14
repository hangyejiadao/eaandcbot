using Algrithms;

using cAlgo.API;

using MessageBox = cAlgo.API.MessageBox;

namespace ThreeHegeApp {
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
    public class ThreeHedgeRobot : Robot {


        [Parameter("从品种1", DefaultValue = "GBPUSD")]
        public string SlaveFirstSymbol { get; set; }

        [Parameter("从品种2", DefaultValue = "USDJPY")]
        public string SlaveSecondSymbol { get; set; }
        private AppForm appForm;
        protected override void OnStart() {
#if DEBUG
            System.Diagnostics.Debugger.Launch();
            Print("Debugging");
#else
    Print("Not Debugging");
#endif
            appForm = new AppForm(this);
            try {
                var thread = new Thread(() => {
                    var res = appForm.ShowDialog();
                });
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
            } catch (Exception ex) {
                MessageBox.Show(ex.ToString());
                throw;
            }

            base.OnStart();
        }
        protected override void OnTick() {
            var first = Symbols.GetSymbol(SlaveFirstSymbol);
            var second = Symbols.GetSymbol(SlaveSecondSymbol);
            appForm.UpdateSymbolInfos(new SymbolDataInfo() {
                Ask = Symbol.Ask,
                Bid = Symbol.Bid,
                Name = Symbol.Name

            }, new SymbolDataInfo() {
                Ask = first.Ask,
                Bid = first.Bid,
                Name = first.Name
            }, new SymbolDataInfo() {
                Ask = second.Ask,
                Bid = second.Bid,
                Name = second.Name

            });
            base.OnTick();
        }




    }
}
