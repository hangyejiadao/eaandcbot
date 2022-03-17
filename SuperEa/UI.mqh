//+------------------------------------------------------------------+
//|                                                          SuperEa |
//|                                  Copyright 2022, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
#import "./lib/WinformControlLibraryExtension.dll"
#import "./lib/Common.dll"
#import "./lib/log4net.dll"
#import "./lib/SuperEa.dll"
#include "./Const.mqh"
#include "../Include/ShuJu.mqh"
#include "../Include/Hua.mqh"
#include "../Include/Jiaoyi.mqh"
#include "./Data.mqh"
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
      string error=InteractionHelper::RunAutoDialog();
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
   string res= InteractionHelper::TestC("asdf");
   printf(res);
  }
//+------------------------------------------------------------------+
