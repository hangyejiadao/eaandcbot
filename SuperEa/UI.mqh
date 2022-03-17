//+------------------------------------------------------------------+
//|                                                          SuperEa |
//|                                  Copyright 2022, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
#import "Common.dll"
#import "SuperEa.dll"
#import "log4net.dll"
#import "SunnyUI.Common.dll"
 
#include "./Const.mqh"
#include "../Include/ShuJu.mqh"
#include "../Include/Hua.mqh"
#include "../Include/Jiaoyi.mqh"
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
class UI
  {
private:
   jiaoyi            mjiaoyi;
   huaduixiang       mhua;
   ShuJu             mshuju;
   void              AutoClickEvent();
public :
   void              UI();
   void              Show();
   void              ClickEvent();

  };
//+------------------------------------------------------------------+


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void UI::UI(void)
  {
   mhua.button(AutoDialog,AutoDialog,20,20,140,20,0,0,10);


  }

//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void UI::AutoClickEvent(void)
  {
   bool res= mhua.GetButtonState(AutoDialog);
   if(res)
     {
      string pa=__PATH__; 
      string d="D:\\Program Files\\MetaTrader 5\\MQL5\\Experts\\mql5\\GuiController\\TradePanel.dll";
      string path="D:\\Program Files\\MetaTrader 5\\MQL5\\Experts\\mql5\\SuperEa\\SuperEa.dll"; 
      string error=GuiController::ShowForm(path ,"Form1");
      mhua.SetObjectState(AutoDialog,false);
      if(error!="")
        {
         printf(error);
        }
     }
  }



//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void UI::Show(void)
  {



  }
//+------------------------------------------------------------------+




//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void UI::ClickEvent(void)
  {
   AutoClickEvent();


  }
//+------------------------------------------------------------------+
