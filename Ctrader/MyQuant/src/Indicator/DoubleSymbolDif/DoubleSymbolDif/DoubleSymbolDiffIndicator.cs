using System.Data;

using cAlgo.API;
using cAlgo.API.Internals;

namespace DoubleSymbolDif {

    [Indicator(IsOverlay = false, TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess, ScalePrecision = 5)]
    public class DoubleSymbolDiffIndicator : Indicator {

        [Parameter("从品种", DefaultValue = "SpotBrent")]
        public string SlaveSymbol { get; set; }
        private Symbol mSlaveSymbol { get; set; }


        [Output("Main", LineColor = "Orange")]
        public IndicatorDataSeries Result { get; set; }

        private Bars slaveBars;
        private Dictionary<DateTime, Bar> slavesdatas = new Dictionary<DateTime, Bar>();

        protected override void Initialize() {
            //var result = System.Diagnostics.Debugger.Launch(); 
            //if (result is false) {
            //    Print("Debugger launch failed");
            //} else {
            //    Print("Debugger launch true");
            //} 
            mSlaveSymbol = Symbols.GetSymbol(SlaveSymbol);
            if (mSlaveSymbol != null) {
                if (slaveBars == null) {
                    slaveBars = MarketData.GetBars(TimeFrame, mSlaveSymbol.Name);
                    slavesdatas = slaveBars.ToDictionary(x => x.OpenTime, x => x);

                }
            }

            base.Initialize();
        }
        public override void Calculate(int index) {
            if (!IsLastBar) {
                var _bar = Bars[index];
                if (slaveBars == null) {
                    return;
                }
                if (slavesdatas.ContainsKey(Bars[index].OpenTime)) {
                    var _slaveItemBar = slavesdatas[Bars[index].OpenTime];
                    if (_slaveItemBar.High == 0) {
                        slaveBars.LoadMoreHistory();
                        slavesdatas = slaveBars.ToDictionary(x => x.OpenTime, x => x);
                        _slaveItemBar = slavesdatas[Bars[index].OpenTime];

                    }
                    if (_slaveItemBar.High != 0) {
                        double tmp = (_bar.Close - _slaveItemBar.Close);
                        Result[index] = tmp;

                        //  Print(index + $" {_bar.OpenTime.ToString("yyyy-MM-dd HH:mm:ss")} " + "   value:" + Result[index]);
                    } else {
                        Result[index] = 0;
                        // Print(index + "no value");
                    }
                } else {
                    slaveBars.LoadMoreHistory();
                    slavesdatas = slaveBars.ToDictionary(x => x.OpenTime, x => x);
                    if (slavesdatas.ContainsKey(Bars[index].OpenTime)) {
                        var _slaveItemBar = slavesdatas[Bars[index].OpenTime];
                        if (_slaveItemBar.High == 0) {
                            slaveBars.LoadMoreHistory();
                            slavesdatas = slaveBars.ToDictionary(x => x.OpenTime, x => x);
                            _slaveItemBar = slavesdatas[Bars[index].OpenTime];

                        }
                        if (_slaveItemBar.High != 0) {
                            double tmp = (_bar.Close - _slaveItemBar.Close);
                            Result[index] = tmp;
                            //  Print(index + $" {_bar.OpenTime.ToString("yyyy-MM-dd HH:mm:ss")} " + "   value:" + Result[index]);
                        } else {
                            Result[index] = 0;
                            // Print(index + "no value");
                        }
                    } 
                }
                 
            } else {
                Console.WriteLine();
                var tmp = Result.ToList().Where(x => !double.IsNaN(x)).ToList();
                var min = tmp.Min();
                var max = tmp.Max();
            } 
        } 
    }
}
