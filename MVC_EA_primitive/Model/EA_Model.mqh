//+------------------------------------------------------------------+
//|                                                     EA_Model.mqh |
//|                                Copyright 2021, Andrei Novichkov. |
//|                    https://www.mql5.com/en/users/andreifx60/news |
//+------------------------------------------------------------------+

bool MaySell(double o, double c) {
   if (o > c) return true;
   return false;
}

bool MayBuy(double o, double c) {
   if (o < c) return true;
   return false;
}

