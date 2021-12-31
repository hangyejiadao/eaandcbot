#include "../Include/Util.mqh"
#include "../Include/jiaoyi.mqh"
#include "../Include/Hua.mqh"
#include "./Model/InputModel.mqh"
#include "./Model/ConstsVar.mqh"
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
class MainDialog
  {
private:
   huaduixiang       mhua;

public:
                     MainDialog();
                    ~ MainDialog();
   void              DrawControls();

  };
//+------------------------------------------------------------------+
MainDialog::MainDialog(void)
  {

  }


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
MainDialog::~MainDialog(void)
  {

  }
//+------------------------------------------------------------------+
void MainDialog::DrawControls()
  {
   /*
   (string name,string text,
                                int x,int y,
                                int xsize,int ysize,
                                int zhongxin=0,color colo=clrRed,
                                int fontsize=10,int sub_window=0,
                                color bgColor=clrMintCream)

   */
     mhua.createdialog(CMainDialog,"",100,100,300,300);
   
  }
//+------------------------------------------------------------------+
