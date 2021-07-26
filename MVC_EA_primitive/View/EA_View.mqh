//+------------------------------------------------------------------+
//|                                                     EA_View.mqh |
//|                                Copyright 2021, Andrei Novichkov. |
//|                    https://www.mql5.com/en/users/andreifx60/news |
//+------------------------------------------------------------------+

int iBuy, iSell;

void InitView(){
   iBuy  = iSell = 0;
}

void CloseBuy()  {iBuy = 0;}

void CloseSell() {iSell = 0;}

void EnterBuy()  {
   if (iBuy  > 0) return;
   if (iSell > 0) CloseSell();
   
   iBuy = 1;
}

void EnterSell() {
   if (iSell > 0) return;
   if (iBuy  > 0) CloseBuy();
   iSell = 1;
}