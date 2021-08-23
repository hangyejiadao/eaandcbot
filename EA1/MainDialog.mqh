//+------------------------------------------------------------------+
//|                                                   MainDialog.mqh |
//|                                  Copyright 2021, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#property copyright "Copyright 2021, MetaQuotes Ltd."
#property link      "https://www.mql5.com"
#property version   "1.00"
#include<Controls\Edit.mqh>
#include<Controls\Label.mqh>
#include<Controls\Button.mqh>
#include<Controls\Dialog.mqh>
class MainDialog:public CAppDialog
  {
private:
   CButton           m_btnopenDialog;
   CButton           m_btncloseDialog;
   CButton           m_autotradeDialog;

public:
                     MainDialog();
                    ~MainDialog();
  };
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
MainDialog::MainDialog()
  {
  }
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
MainDialog::~MainDialog()
  {
  }
//+------------------------------------------------------------------+
