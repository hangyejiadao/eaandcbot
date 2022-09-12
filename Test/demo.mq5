//+------------------------------------------------------------------+
//|                                                         demo.mq5 |
//|                                           Copyright 20XX, MyName |
//|                                          https://www.mysite.com/ |
//+------------------------------------------------------------------+
#import "SuperEa.dll"

//+------------------------------------------------------------------+
//| Expert initialization function                                   |
//+------------------------------------------------------------------+
int OnInit() {
   string s = TerminalInfoString(TERMINAL_PATH);
   string datap = TerminalInfoString(TERMINAL_DATA_PATH);
   string ddd = TerminalInfoString(TERMINAL_COMMONDATA_PATH);
   Print("TERMINAL_PATH = ", TerminalInfoString(TERMINAL_PATH));
   Print("TERMINAL_DATA_PATH = ", TerminalInfoString(TERMINAL_DATA_PATH));
   Print("TERMINAL_COMMONDATA_PATH = ", TerminalInfoString(TERMINAL_COMMONDATA_PATH));
   string res = InteractionHelper::Test();
   return(INIT_SUCCEEDED);
}

//+------------------------------------------------------------------+
//| Expert deinitialization function                                 |
//+------------------------------------------------------------------+
void OnDeinit(const int reason) {
}

//+------------------------------------------------------------------+
//| Expert tick function                                             |
//+------------------------------------------------------------------+
void OnTick() {
}

//+------------------------------------------------------------------+
//+------------------------------------------------------------------+
