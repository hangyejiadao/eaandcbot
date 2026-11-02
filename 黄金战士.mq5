//+------------------------------------------------------------------+
//|                                             
//|                                           
//+------------------------------------------------------------------+
#property link        "QQ:372852173"
#property copyright   " QQ:372852173        →点击在线交流←  "
#property version     ""
#property description "量化能跑24小时吗？其实也可以，但绝不是当甩手掌柜，谁也不想睡着起来就爆仓对吧？前提有两个"
#property description "第一，根据时段，做好仓位管理，市场是全天候的，但波动不是。"
#property description "第二，必须加上手动干预EA再牛，也只是个程序，没那么智能有“风险嗅觉”"
#property description "记住：该停就停，这不是怂，是留得青山在，才有后续赚钱的机会。"
#property description "量化真正的精髓，是“EA执行，人脑风控” "  
#property description "投资有风险，入市需谨慎，本EA只作为交易辅助工具，不作任何盈利保证,盈亏由使用者承担全部责任！"
#property description   ""

#include <Trade\Trade.mqh>
#include <Trade\PositionInfo.mqh>
#include <Trade\OrderInfo.mqh>

input string 友情提示="<<交易有风险，投资者盈亏自担>>";
input bool 显示作者标识 = true;
input string 作者标识 = "战凌云";
input bool 信息提醒开关 = false;
input string 加仓说明 = "自定义手数，可自由调整！";
input string 下单手数="0.01,0.01,0.01,0.01,0.01,0.01,0.01,0.02,0.02,0.02,0.02,0.05,0.05,0.06,0.06,0.07,0.07,0.08,0.08,0.09,0.1,0.15,0.19,0.23,0.26,0.29,0.3,0.35,0.4,0.5,0.6,0.7,0.8,0.9,1,1,2";
input string 说明1="下面是最大手数";
input double MaxLot = 2.0;
input string 说明2="下面间距";
input double BaseInterval_input = 100;
double BaseInterval = 100;
input string 逃跑说明 = "单数超过26单，手数变得很大，必须尽快逃跑，下面是逃跑金额！";
input double 当前最大手数启动逃跑计划 = 1;
input double 整体止盈美金逃跑计划 = 15;
string 说明3="下面参数黄金三位数加0";
input double 单独一单盈利点位 = 100;
string 说明4="下面参数黄金三位数加0";
input double 交叉出场两单盈利点位 = 100;
string 说明5="下面参数黄金三位数加0";
input double 超过七单后的平均出场点位 = 100;

string noteBuy="";
string noteSell="";
int slippage=30; 
double lotBuy = 0.01;
double lotSell = 0.01;
int magicNo=19821975;
double 起步手数 = 0.01;
int 分段系数 = 1;
bool 买卖手数分开 = false;
bool 是否启动逆追单 = true;
double 回头启动系数 = 1.3;
bool 是否启动网格单 = true;
double 止损美金 = 100000;
double 盈利点位 = 99;
double 最大盈利金额 = 1;
bool 是否剪尾巴 = false;
bool 是否累计整体止盈 = true;
double 剪尾巴系数 = 1.5;
double 总盈利手数 = 0.01;
double 当天盈利手数 = 0.01;
double 总累积金额 = 0; 
double highPrice = 3000;
double lowPrice = 0.1;
double highPrice_notClose = 6000;
double lowPrice_notClose = 0.06;
double intervalBuy = 100;
double intervalSell = 100;
double totalCutProfits = 0;
bool 买单开仓 = true;
bool 卖单开仓 = true;
bool 暂停下单 = false;
int TimePrev = 0;
bool 新K行情过滤 = true;
double stepLot = 0.01;
int 差异单数 = 10;
double 平台止损位 = 0;
double 起步点位 = 50;
double 隔开点位追单 = 50;
int currentTimeLine = 0;
int hourTimeLine = 0;
double totalLotsSoFar = 0;
double 网格点位 = 36;
double 隔开秒数 = 1;
double 点位去推出追单 = 160;
double 下单差异手数 = 0.03;
double 下单差异系数 = 3;
double sellLots = 0;
double buyLots = 0;
double profitsBuy = 0;
double profitsSell = 0;
int lossNumberBuy = 0;
int lossNumberSell = 0;
double buyOrSell_global = -1;
double lowestBuyPrice = 0;
double highestSellPrice = 0;
int buyNumber_global = 0;
int sellNumber_global = 0;
double 三十或三百 = 30;
double 七十或七百 = 70;
double StartLot = 0.01;
string 手数[];
double 手数Double[];
bool 是否启动时控制 = false;
int 不做单小时一 = 20;
int 不做单小时二 = 21;
int 不做单小时三 = 22;
int 不做单小时四 = 23;
int 不做单小时五 = 26;
int 不做单小时六 = 26;
int 不做单小时七 = 26;
int 不做单小时八 = 26;
int 不做单小时九 = 26;
int 不做单小时十 = 26;
int 不做单小时十一 = 26;
int 不做单小时十二 = 26;
int 不做单小时十三 = 26;
int 不做单小时十四 = 26;
int 不做单小时十五 = 26;
int 不做单小时十六 = 26;
double limitTakeProfit = 0;
double 隔开时间去检查历史手数 = 1800;
bool 是否启动止损 = true;
input double 止损金额 = 200000;
bool 是否启动盈保护 = false;
string DateEdited = "2025.05.07";

datetime lastUITimeUpdate = 0;
int lastPositionsTotal = -1;
int lastOrdersTotal = -1;

double label_YDISTANCE;
color 颜色1;
color 颜色2;
color 颜色3;
double 总盈亏 = 0.0;
double 空单盈亏 = 0.0;
double 多单盈亏 = 0.0;
double 多单手数 = 0.0;
double 空单手数 = 0.0;
int    多单单数 = 0;
int    空单单数 = 0;
double double_点差 = 0.0;
string str_点差 = "";
double Magin_Level = 0.0;
double Prepayment_Ratio = 0.0;
string str_Ratio = "";
double 多单累积 = 0;
string str_多单手数 = "";
double 空单累积 = 0;
string str_空单手数 = "";
double 最大浮亏 = 0;
string str_最大浮亏 = "";
double 最小净值 = 1000000;
string str_最小净值 = "";

CTrade trade;
CPositionInfo positionInfo;
COrderInfo orderInfo;

int OnInit()
{
    trade.SetExpertMagicNumber(magicNo);
    trade.SetDeviationInPoints(slippage);
    trade.SetTypeFilling(ORDER_FILLING_IOC);
    
    StringSplit(下单手数,StringGetCharacter(",",0),手数); 
    ArrayResize(手数Double,ArraySize(手数));
    for(int k=0;k<ArraySize(手数);k++)
    {
        手数Double[k]=StringToDouble(手数[k]);
    } 
    StartLot = 手数Double[0];
    
    if(GetBuyLimitTakeProfit()==0)
    {
        trade.BuyLimit(0.01, 1.0, _Symbol, 0, 666, ORDER_TIME_GTC, 0, "111多出;777平;444移;888停");
    }
    Alert(GetBuyLimitTakeProfit());
    
    totalLotsSoFar = GetHistoryTotalLots()+GetAllOrderLots();
    GlobalVariableSet("globalTotal",totalLotsSoFar);
    
    平台止损位 = (double)SymbolInfoInteger(_Symbol,SYMBOL_TRADE_STOPS_LEVEL);
    
    BaseInterval = BaseInterval_input;
    if(StringFind(_Symbol,"XAUUSD")>=0 && _Digits==3)
    {
        BaseInterval = BaseInterval*10;
        三十或三百 = 三十或三百*10;
        七十或七百 = 七十或七百*10;
        起步点位 = 起步点位*10;
        隔开点位追单 = 隔开点位追单*10;
        网格点位 = 网格点位*10;
        点位去推出追单 = 点位去推出追单*10;
    }
    intervalBuy = BaseInterval;
    intervalSell = BaseInterval;
    
    CreateAllLabels();
    EventSetMillisecondTimer(1000);     
    return(INIT_SUCCEEDED);
}
  
void OnDeinit(const int reason)
{
    EventKillTimer();
    ObjectsDeleteAll(0);
}
  
void OnTick() 
{
    limitTakeProfit = GetBuyLimitTakeProfit();
    if(limitTakeProfit==444) ExpertRemove();
    
    if(limitTakeProfit==777)
    {
        CloseAllOrders();
        Sleep(1000);
        trade.BuyLimit(0.01, 1.0, _Symbol, 0, 666, ORDER_TIME_GTC, 0, "111多出;777平;444移;888停");
        return;
    }
    if(limitTakeProfit==888 && PositionsTotal()==0)
    {
        return;
    }
    
    if(是否启动时控制==true)
    {
        if(是否在不做单的时间段()==true && PositionsTotal()==0)
        {
            return;
        }
    }
    
    datetime currentTime = TimeCurrent();
    int currentPositionsTotal = PositionsTotal();
    int currentOrdersTotal = OrdersTotal();
    
    if((int)(currentTime - lastUITimeUpdate) >= 1 || currentPositionsTotal != lastPositionsTotal || currentOrdersTotal != lastOrdersTotal)
    {
        lastUITimeUpdate = currentTime;
        lastPositionsTotal = currentPositionsTotal;
        lastOrdersTotal = currentOrdersTotal;
        SetAllLabelsTextAndColor();
    }
    
    lowestBuyPrice = GetLowestBuyPrice();
    highestSellPrice = GetHighestSellPrice();
    
    sellLots = GetOrderLotsSell();
    buyLots = GetOrderLotsBuy();
    profitsBuy = RunningProfitsByType(POSITION_TYPE_BUY);  
    profitsSell = RunningProfitsByType(POSITION_TYPE_SELL);   
    
    buyNumber_global = GetBuyOrderNumber();
    sellNumber_global = GetSellOrderNumber();
    
    double latestBuyLot = GetLatestLotsByType(POSITION_TYPE_BUY);
    double latestSellLot = GetLatestLotsByType(POSITION_TYPE_SELL);
    
    if(是否启动止损==true && profitsBuy+profitsSell<-止损金额)
    {
        CloseAllOrders();
    }
    
    if(buyNumber_global <= 2)
    {
        CloseProfitBuyOrder();
    }
    if((buyNumber_global == 3 || buyNumber_global == 4) && 是否可以进行交叉平仓(POSITION_TYPE_BUY,1)==true)
    {
        关闭最后和中间单(POSITION_TYPE_BUY,1);
    }
    if((buyNumber_global == 5 || buyNumber_global == 5) && 是否可以进行交叉平仓(POSITION_TYPE_BUY,2)==true)
    {
        关闭最后和中间单(POSITION_TYPE_BUY,2);
    }
    if((buyNumber_global == 6 || buyNumber_global == 7) && 是否可以进行交叉平仓(POSITION_TYPE_BUY,3)==true)
    {
        关闭最后和中间单(POSITION_TYPE_BUY,3);
    }
    
    if(buyNumber_global >= 8)
    {
        double takeProfit = CheckIfTakeProfitIsZero(POSITION_TYPE_BUY);
        if(takeProfit==0)
        {
            ModifyTakeProfitValue(POSITION_TYPE_BUY,计算所有买单出场平均止盈价位());
        }
        double ask = SymbolInfoDouble(_Symbol,SYMBOL_ASK);
        if(是否启动盈保护==true && takeProfit>0 && ask > takeProfit - 三十或三百*_Point && CheckIfStopLossIsZero(POSITION_TYPE_BUY)==true)
        {
            ModifyStopLossValue(POSITION_TYPE_BUY,takeProfit - 七十或七百*_Point);
        }
    }
    
    if(sellNumber_global <= 2)
    {
        CloseProfitSellOrder();
    }
    if((sellNumber_global == 3 || sellNumber_global == 4) && 是否可以进行交叉平仓(POSITION_TYPE_SELL,1)==true)
    {
        关闭最后和中间单(POSITION_TYPE_SELL,1);
    }
    if((sellNumber_global == 5 || sellNumber_global == 5) && 是否可以进行交叉平仓(POSITION_TYPE_SELL,2)==true)
    {
        关闭最后和中间单(POSITION_TYPE_SELL,2);
    }
    if((sellNumber_global == 6 || sellNumber_global == 7) && 是否可以进行交叉平仓(POSITION_TYPE_SELL,3)==true)
    {
        关闭最后和中间单(POSITION_TYPE_SELL,3);
    }
    
    if(sellNumber_global >= 8)
    {
        double takeProfit_sell = CheckIfTakeProfitIsZero(POSITION_TYPE_SELL);
        if(takeProfit_sell==0)
        {
            ModifyTakeProfitValue(POSITION_TYPE_SELL,计算所有卖单出场平均止盈价位());
        }
        double bid = SymbolInfoDouble(_Symbol,SYMBOL_BID);
        if(是否启动盈保护==true && takeProfit_sell>0 && bid < takeProfit_sell + 三十或三百*_Point && CheckIfStopLossIsZero(POSITION_TYPE_SELL)==true)
        {
            ModifyStopLossValue(POSITION_TYPE_SELL,takeProfit_sell + 七十或七百*_Point);
        }
    }
    
    if(buyNumber_global < 8 && profitsBuy > buyLots*超过七单后的平均出场点位)
    {
        CloseAllOrdersByType(POSITION_TYPE_BUY);
        Sleep(1000);
    }
    if(sellNumber_global < 8 && profitsSell > sellLots*超过七单后的平均出场点位)
    {
        CloseAllOrdersByType(POSITION_TYPE_SELL);
        Sleep(1000);
    }
    
    if(buyNumber_global >= 8 && profitsBuy > buyLots*105)
    {
        CloseAllOrdersByType(POSITION_TYPE_BUY);
        Sleep(1000);
    }
    if(sellNumber_global >= 8 && profitsSell > sellLots*105)
    {
        CloseAllOrdersByType(POSITION_TYPE_SELL);
        Sleep(1000);
    }
    
    if(latestBuyLot >= 当前最大手数启动逃跑计划 && profitsBuy > 整体止盈美金逃跑计划)
    {
        CloseAllOrdersByType(POSITION_TYPE_BUY);
        Sleep(1000);
    }
    if(latestSellLot >= 当前最大手数启动逃跑计划 && profitsSell > 整体止盈美金逃跑计划)
    {
        CloseAllOrdersByType(POSITION_TYPE_SELL);
        Sleep(1000);
    }
    
    if((int)(currentTime-currentTimeLine)>=10)
    {  
        if(信息提醒开关)
        {
            Alert("当前下单隔开单点位是：" + DoubleToString(BaseInterval,0));
            Alert("买单单数: " + IntegerToString(buyNumber_global) + "; 卖单单数: " + IntegerToString(sellNumber_global));
        }
        currentTimeLine = (int)currentTime;
    }
    
    if((int)(currentTime-hourTimeLine)>隔开时间去检查历史手数)
    {
        GlobalVariableSet("globalTotal",GetHistoryTotalLots());
        hourTimeLine = (int)currentTime;
    }

    if(IfCanMakeBuyOrder()) 
    {
        MakeBuyOrder();
    }
    
    if(IfCanMakeSellOrder()) 
    {
        MakeSellOrder();       
    }
}

double GetUserLot(int orderNo)
{
    double CurrLot = 0;
    int arraySize = ArraySize(手数Double);
    if(orderNo>=0 && orderNo<arraySize)
    {
        CurrLot = 手数Double[orderNo];
    }
 
    if(CurrLot > MaxLot) CurrLot = MaxLot;
    if(CurrLot < StartLot) CurrLot = StartLot;
  
    if(CurrLot == 0) CurrLot = StartLot;
  
    if(arraySize>0 && orderNo>=arraySize)
    {
        CurrLot = MaxLot;
    }
    
    double minLot = SymbolInfoDouble(_Symbol,SYMBOL_VOLUME_MIN);
    double maxLot = SymbolInfoDouble(_Symbol,SYMBOL_VOLUME_MAX);
    double stepLotLocal = SymbolInfoDouble(_Symbol,SYMBOL_VOLUME_STEP);
    
    CurrLot = MathFloor(CurrLot / stepLotLocal) * stepLotLocal;
    if(CurrLot < minLot) CurrLot = minLot;
    if(CurrLot > maxLot) CurrLot = maxLot;
    
    return(CurrLot);
}

void MakeBuyOrder() 
{
    lotBuy = GetUserLot(buyNumber_global);
    总盈利手数 = NormalizeDouble(GlobalVariableGet("globalTotal"),2);
    总累积金额 = NormalizeDouble(总累积金额,0);
    当天盈利手数 = GetClosedLotsByToday();
    if(显示作者标识)
        noteBuy = 作者标识;
    else
        noteBuy = DoubleToString(GetOrderLotsBuy()+lotBuy,2) + "-" + DoubleToString(GetOrderLotsSell(),2) + "L:" + DoubleToString(总盈利手数,2) + "/" + DoubleToString(当天盈利手数,2) + "-" + DoubleToString(总累积金额,0);
    
    double ask = SymbolInfoDouble(_Symbol,SYMBOL_ASK);
    if(trade.Buy(lotBuy, _Symbol, ask, 0, 0, noteBuy))
    {
        Print(_Symbol+" 多单入场成功！ "+DoubleToString(lotBuy,2));
    }
    else
    {
        Print(_Symbol+" 多单入场失败: "+IntegerToString(GetLastError())); 
    }
}
   
void MakeSellOrder() 
{
    lotSell = GetUserLot(sellNumber_global);
    总盈利手数 = NormalizeDouble(GlobalVariableGet("globalTotal"),2);
    总累积金额 = NormalizeDouble(总累积金额,0);
    当天盈利手数 = GetClosedLotsByToday();
    if(显示作者标识)
        noteSell = 作者标识;
    else
        noteSell = DoubleToString(GetOrderLotsSell()+lotSell,2) + "-" + DoubleToString(GetOrderLotsBuy(),2) + "L:" + DoubleToString(总盈利手数,2) + "/" + DoubleToString(当天盈利手数,2) + "-" + DoubleToString(总累积金额,0);
    
    double bid = SymbolInfoDouble(_Symbol,SYMBOL_BID);
    if(trade.Sell(lotSell, _Symbol, bid, 0, 0, noteSell))
    {
        Print(_Symbol+" 空单入场成功！ "+DoubleToString(lotSell,2));
    }
    else
    {
        Print(_Symbol+" 空单入场失败: "+IntegerToString(GetLastError()));
    }
}

bool IfCanMakeBuyOrder()
{
    bool canBuy = false;
    double ask = SymbolInfoDouble(_Symbol,SYMBOL_ASK);
    
    if(buyNumber_global == 0)
    {
        return true;
    }
    
    if(buyNumber_global > 0)
    {
        if(ask < lowestBuyPrice && lowestBuyPrice - ask >= BaseInterval*_Point)
        {
            return true;
        }  
    }
    return canBuy;
}

bool IfCanMakeSellOrder()
{
    double bid = SymbolInfoDouble(_Symbol,SYMBOL_BID);
    if(sellNumber_global == 0)
    {
        return true;
    }
    
    if(sellNumber_global > 0)
    {
        if(bid > highestSellPrice && bid - highestSellPrice >= BaseInterval*_Point)
        {
            return true;
        }
    }
    return false;
}

int GetBuyOrderNumber()
{
    int buyerOrderNumber = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == POSITION_TYPE_BUY)
            {
                buyerOrderNumber++;
            }
        }
    }
    return buyerOrderNumber;
}

int GetWebBuyOrderNumber()
{
    int buyerOrderNumber = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == POSITION_TYPE_BUY && positionInfo.StopLoss() == lowPrice_notClose)
            {
                buyerOrderNumber++;
            }
        }
    }
    return buyerOrderNumber;
}

int GetSellOrderNumber()
{
    int sellOrderNumber = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == POSITION_TYPE_SELL)
            {
                sellOrderNumber++;
            }
        }
    }
    return sellOrderNumber;
}

int GetWebSellOrderNumber()
{
    int sellOrderNumber = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == POSITION_TYPE_SELL && positionInfo.StopLoss() == highPrice_notClose)
            {
                sellOrderNumber++;
            }
        }
    }
    return sellOrderNumber;
}

int GetAllOrderNumber()
{
    int allOrderNumber = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            allOrderNumber++;
        }
    }
    return allOrderNumber;
}

double GetHighestBuyPrice()
{
    double highestPrice = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == POSITION_TYPE_BUY)
            {
                if(positionInfo.PriceOpen() > highestPrice)
                {
                    highestPrice = positionInfo.PriceOpen();
                }
            }
        }
    }
    return highestPrice;
}

ulong GetTicketFromHighestBuyPrice()
{
    double highestPrice = 0;
    ulong ticket = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == POSITION_TYPE_BUY)
            {
                if(positionInfo.PriceOpen() > highestPrice)
                {
                    ticket = positionInfo.Ticket();
                }
            }
        }
    }
    return ticket;
}

double GetLowestBuyPrice()
{
    double lowestPrice = 1000000;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == POSITION_TYPE_BUY)
            {
                if(positionInfo.PriceOpen() < lowestPrice)
                {
                    lowestPrice = positionInfo.PriceOpen();
                }
            }
        }
    }
    return lowestPrice;
}

double GetHighestSellPrice()
{
    double highestPrice = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == POSITION_TYPE_SELL)
            {
                if(positionInfo.PriceOpen() > highestPrice)
                {
                    highestPrice = positionInfo.PriceOpen();
                }
            }
        }
    }
    return highestPrice;
}

double GetLowestSellPrice()
{
    double lowestPrice = 10000;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == POSITION_TYPE_SELL)
            {
                if(positionInfo.PriceOpen() < lowestPrice)
                {
                    lowestPrice = positionInfo.PriceOpen();
                }
            }
        }
    }
    return lowestPrice;
}

ulong GetTicketFromLowestSellPrice()
{
    double lowestPrice = 10000;
    ulong ticket = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == POSITION_TYPE_SELL)
            {
                if(positionInfo.PriceOpen() < lowestPrice)
                {
                    ticket = positionInfo.Ticket();
                }
            }
        }
    }
    return ticket;
}

double GetHighestBuyProfit()
{
    double highestProfit = -10000;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == POSITION_TYPE_BUY)
            {
                if(positionInfo.Profit() > highestProfit)
                {
                    highestProfit = positionInfo.Profit();
                }
            }
        }
    }
    return highestProfit;
}

double GetHighestSellProfit()
{
    double highestProfit = -10000;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == POSITION_TYPE_SELL)
            {
                if(positionInfo.Profit() > highestProfit)
                {
                    highestProfit = positionInfo.Profit();
                }
            }
        }
    }
    return highestProfit;
}

double GetSmallesttLotByType(ENUM_POSITION_TYPE type)
{
    double smalletsLot = 100;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == type)
            {
                if(positionInfo.Volume() < smalletsLot)
                {
                    smalletsLot = positionInfo.Volume();
                }
            }
        }
    }
    return smalletsLot;
}

double GetBiggestLotByType(ENUM_POSITION_TYPE type)
{
    double biggestLot = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == type)
            {
                if(positionInfo.Volume() > biggestLot)
                {
                    biggestLot = positionInfo.Volume();
                }
            }
        }
    }
    return biggestLot;
}

double GetBiggestLotBuyAndSell()
{
    double biggestLot = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.Volume() > biggestLot)
            {
                biggestLot = positionInfo.Volume();
            }
        }
    }
    return biggestLot;
}

double GetMiddlePrice()
{
    double middlePrice = 0;
    middlePrice = (GetHighestPriceAll()+GetLowestPriceAll())*0.5;
    return middlePrice;
}

double GetLowestPriceAll()
{
    double lowestPrice = 1000000;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PriceOpen() < lowestPrice)
            {
                lowestPrice = positionInfo.PriceOpen();
            }
        }
    }
    return lowestPrice;
}

double GetHighestPriceAll()
{
    double highestPrice = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PriceOpen() > highestPrice)
            {
                highestPrice = positionInfo.PriceOpen();
            }
        }
    }
    return highestPrice;
}

double GetHighestPrice(int buyOrSell)
{
    double highestPrice = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if((int)positionInfo.PositionType() == buyOrSell)
            {
                if(positionInfo.PriceOpen() > highestPrice)
                {
                    highestPrice = positionInfo.PriceOpen();
                }
            }
        }
    }
    return highestPrice;
}

double GetLowestPrice(int buyOrSell)
{
    double lowestPrice = 100000;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if((int)positionInfo.PositionType() == buyOrSell)
            {
                if(positionInfo.PriceOpen() < lowestPrice)
                {
                    lowestPrice = positionInfo.PriceOpen();
                }
            }
        }
    }
    return lowestPrice;
}

double GetOrderLotsBuy()
{
    double orderLots = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == POSITION_TYPE_BUY)
            {
                orderLots += positionInfo.Volume();
            }
        }
    }
    return orderLots;
}

double GetOrderLotsSell()
{
    double orderLots = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == POSITION_TYPE_SELL)
            {
                orderLots += positionInfo.Volume();
            }
        }
    }
    return orderLots;
}

double GetOrderLotsThisSymbol()
{
    double orderLots = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            orderLots += positionInfo.Volume();
        }
    }
    return orderLots;
}

double GetAllOrderLots()
{
    double orderLots = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Magic()==magicNo)
        {
            orderLots = orderLots + positionInfo.Volume();
        }
    }
    return orderLots;
}

double RunningProfits()
{
    double count=0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Magic()==magicNo && positionInfo.Symbol()==_Symbol)
        {
            count += positionInfo.Profit() + positionInfo.Commission() + positionInfo.Swap();
        }
    }
    return(count);
}

double RunningProfitsByType(ENUM_POSITION_TYPE type)
{
    double count=0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Magic()==magicNo && positionInfo.Symbol()==_Symbol)
        {
            if(positionInfo.PositionType() == type)
            {
                count += positionInfo.Profit() + positionInfo.Commission() + positionInfo.Swap();
            }
        }
    }
    return(count);
}

double GetProfitsFromWinningOrders()
{
    double count=0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.Profit()>0)
            {
                count += positionInfo.Profit() + positionInfo.Commission() + positionInfo.Swap();
            }
        }
    }
    return(count);
}

double GetOrderProfitsByType(ENUM_POSITION_TYPE type)
{
    double count=0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==type)
        {
            count += positionInfo.Profit() + positionInfo.Commission() + positionInfo.Swap();
        }
    }
    return(count);
}

void CloseAllOrders()
{
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            double vol = positionInfo.Volume();
            ENUM_POSITION_TYPE posType = positionInfo.PositionType();
            trade.PositionClose(positionInfo.Ticket());
            if(信息提醒开关) Alert(_Symbol+" 所有的单子已经关闭！ "+DoubleToString(vol,2));
            总累积金额=0;
            totalCutProfits=0;
            当天盈利手数 += vol;
            总盈利手数 += vol;
            GlobalVariableSet("globalTotal",总盈利手数);
            if(posType==POSITION_TYPE_BUY){
                多单累积 += vol;
            }
            if(posType==POSITION_TYPE_SELL){
                空单累积 += vol;
            }
        }
    }
    
    for(int i=OrdersTotal()-1;i>=0;i--)
    {
        if(orderInfo.SelectByIndex(i) && orderInfo.Symbol()==_Symbol && orderInfo.Magic()==magicNo)
        {
            trade.OrderDelete(orderInfo.Ticket());
        }
    }
}

void CloseAllOrdersByType(ENUM_POSITION_TYPE type)
{
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType()==type)
            {
                trade.PositionClose(positionInfo.Ticket());
                if(信息提醒开关) Alert(_Symbol+" 的类型为：" + IntegerToString((int)type) + "-的单子已经关闭！ "+DoubleToString(positionInfo.Volume(),2));
                总累积金额 = 0;
                多单累积 = 0;
                空单累积 = 0;
            }
        }
    }
}

void CloseAllOrdersAllSymbols()
{
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i))
        {
            trade.PositionClose(positionInfo.Ticket());
            if(信息提醒开关) Alert(_Symbol+" 所有货币对的单子已经关闭！ "+DoubleToString(positionInfo.Volume(),2));
        }
    }
    for(int i=OrdersTotal()-1;i>=0;i--)
    {
        if(orderInfo.SelectByIndex(i))
        {
            trade.OrderDelete(orderInfo.Ticket());
        }
    }
}

void CloseProfitBuyOrder()
{
    double orderProfits = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == POSITION_TYPE_BUY && positionInfo.Profit()>=positionInfo.Volume()*单独一单盈利点位)
            {
                trade.PositionClose(positionInfo.Ticket());
                orderProfits = positionInfo.Profit();
                if(信息提醒开关) Alert(_Symbol+" 盈利的买单已经关闭！ 手数: "+DoubleToString(positionInfo.Volume(),2) + "利润: " + DoubleToString(orderProfits,2));
                totalCutProfits += positionInfo.Profit() + positionInfo.Commission() + positionInfo.Swap();
                总累积金额 += positionInfo.Profit() + positionInfo.Commission() + positionInfo.Swap();
                break;
            }
        }
    }
}

void CloseProfitSellOrder()
{
    double orderProfits = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == POSITION_TYPE_SELL && positionInfo.Profit()>=positionInfo.Volume()*单独一单盈利点位)
            {
                trade.PositionClose(positionInfo.Ticket());
                orderProfits = positionInfo.Profit();
                if(信息提醒开关) Alert(_Symbol+" 盈利的卖单已经关闭！ 手数: "+DoubleToString(positionInfo.Volume(),2) + "利润: " + DoubleToString(orderProfits,2));
                totalCutProfits += positionInfo.Profit() + positionInfo.Commission() + positionInfo.Swap();
                总累积金额 += positionInfo.Profit() + positionInfo.Commission() + positionInfo.Swap();
                break;
            }
        }
    }
}

double GetLatestLotsByType(ENUM_POSITION_TYPE type)
{
    double orderLots = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == type)
            {
                orderLots = positionInfo.Volume();
                break;
            }
        }
    }
    return orderLots;
}

double GetLatestProfitByType(ENUM_POSITION_TYPE type)
{
    double latestProfit = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == type)
            {
                latestProfit = positionInfo.Profit();
                break;
            }
        }
    }
    return latestProfit;
}

double GetEarliestLotsByType(ENUM_POSITION_TYPE type)
{
    double orderLots = 0;
    for(int i=0;i<PositionsTotal();i++)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == type)
            {
                orderLots = positionInfo.Volume();
                break;
            }
        }
    }
    return orderLots;
}

double GetEarliestProfitByType(ENUM_POSITION_TYPE type)
{
    double earliestProfit = 0;
    for(int i=0;i<PositionsTotal();i++)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == type)
            {
                earliestProfit = positionInfo.Profit();
                break;
            }
        }
    }
    return earliestProfit;
}

double GetLatestLots()
{
    double orderLots = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            orderLots = positionInfo.Volume();
            break;
        }
    }
    return orderLots;
}

double GetLatestPriceByType(ENUM_POSITION_TYPE type)
{
    double latestPrice = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == type)
            {
                latestPrice = positionInfo.PriceOpen();
                break;
            }
        }
    }
    return latestPrice;
}

double GetLatestStopLossByType(ENUM_POSITION_TYPE type)
{
    double latestStopLoss = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == type)
            {
                latestStopLoss = positionInfo.StopLoss();
                break;
            }
        }
    }
    return latestStopLoss;
}

ulong GetLatestTicketByType(ENUM_POSITION_TYPE type)
{
    ulong ticket = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType()==type)
            {
                ticket = positionInfo.Ticket();
                break;
            }
        }
    }
    return ticket;
}

ulong GetEarliestTicketByType(ENUM_POSITION_TYPE type)
{
    ulong ticket = 0;
    for(int i=0;i<PositionsTotal();i++)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType()==type)
            {
                ticket = positionInfo.Ticket();
                break;
            }
        }
    }
    return ticket;
}

double GetGreatestLoss()
{
    double greatestLoss = 0;
    double greatestLossSwapComm = 0;
    double tempProfit = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            tempProfit = positionInfo.Profit()/positionInfo.Volume();
            if((positionInfo.StopLoss()!=lowPrice_notClose && positionInfo.StopLoss()!=highPrice_notClose) && tempProfit<greatestLoss)
            {
                greatestLoss = tempProfit;
                greatestLossSwapComm = positionInfo.Profit() + positionInfo.Swap() + positionInfo.Commission();
            }
        }
    }
    return greatestLossSwapComm;
}

double GetGreatestLossByType(ENUM_POSITION_TYPE type)
{
    double greatestLoss = 0;
    double greatestLossSwapComm = 0;
    double tempProfit = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==type)
        {
            tempProfit = positionInfo.Profit()/positionInfo.Volume();
            if((positionInfo.StopLoss()!=lowPrice_notClose && positionInfo.StopLoss()!=highPrice_notClose) && tempProfit<greatestLoss)
            {
                greatestLoss = tempProfit;
                greatestLossSwapComm = positionInfo.Profit() + positionInfo.Swap() + positionInfo.Commission();
            }
        }
    }
    return greatestLossSwapComm;
}

double GetGreatestProfit()
{
    double greatestProfit = 0;
    double greatestLossSwapComm = 0;
    double tempProfit = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            tempProfit = positionInfo.Profit()/positionInfo.Volume();
            if(tempProfit > greatestProfit)
            {
                greatestProfit = tempProfit;
                greatestLossSwapComm = positionInfo.Profit() + positionInfo.Swap() + positionInfo.Commission();
            }
        }
    }
    return greatestLossSwapComm;
}

double GetGreatestLossOpenPrice()
{
    double greatestLoss = 0;
    double openPrice = 0;
    double tempProfit = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            tempProfit = positionInfo.Profit()/positionInfo.Volume();
            if(tempProfit<greatestLoss)
            {
                greatestLoss = tempProfit;
                openPrice = positionInfo.PriceOpen();
            }
        }
    }
    return openPrice;
}

double GetGreatestProfitByType(ENUM_POSITION_TYPE type)
{
    double greatestProfit = 0;
    double greatestLossSwapComm = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==type)
        {
            if(positionInfo.Profit()>greatestProfit)
            {
                greatestProfit = positionInfo.Profit();
                greatestLossSwapComm = positionInfo.Profit() + positionInfo.Swap() + positionInfo.Commission();
            }
        }
    }
    return greatestLossSwapComm;
}

ulong GetGreatestProfitTicketByType(ENUM_POSITION_TYPE type)
{
    double greatestProfit = 0;
    ulong ticket = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==type)
        {
            if(positionInfo.Profit()>greatestProfit)
            {
                greatestProfit = positionInfo.Profit();
                ticket = positionInfo.Ticket();
            }
        }
    }
    return ticket;
}

ulong GetGreatestLossTicket()
{
    double greatestLoss = 0;
    ulong ticket = 0;
    double tempProfit = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            tempProfit = positionInfo.Profit()/positionInfo.Volume();
            if((positionInfo.StopLoss()!=lowPrice_notClose && positionInfo.StopLoss()!=highPrice_notClose) && tempProfit<greatestLoss)
            {
                greatestLoss = tempProfit;
                ticket = positionInfo.Ticket();
            }
        }
    }
    if(greatestLoss>0)
        ticket = -1;
    return ticket;
}

ulong GetGreatestLossTicketByType(ENUM_POSITION_TYPE type)
{
    double greatestLoss = 0;
    ulong ticket = 0;
    double tempProfit = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==type)
        {
            tempProfit = positionInfo.Profit()/positionInfo.Volume();
            if((positionInfo.StopLoss()!=lowPrice_notClose && positionInfo.StopLoss()!=highPrice_notClose) && tempProfit<greatestLoss)
            {
                greatestLoss = tempProfit;
                ticket = positionInfo.Ticket();
            }
        }
    }
    if(greatestLoss>0)
        ticket = -1;
    return ticket;
}

void CloseGreatestLossOrder()
{
    ulong greatest = GetGreatestLossTicket();
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.Ticket()==greatest)
            {
                trade.PositionClose(positionInfo.Ticket());
                if(信息提醒开关) Alert(positionInfo.Symbol()+" 的利润为：" + DoubleToString(positionInfo.Profit(),2) + " 的最大亏损单子已关闭！手数： "+DoubleToString(positionInfo.Volume(),2));
                totalCutProfits = 0;
                总累积金额 += positionInfo.Profit() + positionInfo.Commission() + positionInfo.Swap();
                当天盈利手数 += positionInfo.Volume();
                总盈利手数 += positionInfo.Volume();
                GlobalVariableSet("globalTotal",总盈利手数);
                if(positionInfo.PositionType()==POSITION_TYPE_BUY){
                    多单累积 += positionInfo.Volume();
                }
                if(positionInfo.PositionType()==POSITION_TYPE_SELL){
                    空单累积 += positionInfo.Volume();
                }
                break;
            }
        }
    }
}

void CloseOrderByTicket(ulong ticket)
{
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.Ticket()==ticket)
            {
                trade.PositionClose(positionInfo.Ticket());
                if(信息提醒开关) Alert(positionInfo.Symbol()+" 的利润为：" + DoubleToString(positionInfo.Profit(),2) + " 的单子已关闭！手数： "+DoubleToString(positionInfo.Volume(),2));
                totalCutProfits += positionInfo.Profit() + positionInfo.Commission() + positionInfo.Swap();
                总累积金额 += positionInfo.Profit() + positionInfo.Commission() + positionInfo.Swap();
                break;
            }
        }
    }
}

void CloseGreatestProfitOrderByType(ENUM_POSITION_TYPE type)
{
    ulong greatest = GetGreatestProfitTicketByType(type);
    double orderProfits = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.Ticket()==greatest)
            {
                trade.PositionClose(positionInfo.Ticket());
                if(信息提醒开关) Alert(positionInfo.Symbol()+" 的利润为：" + DoubleToString(positionInfo.Profit(),2) + " 的最大盈利单子已关闭！手数： "+DoubleToString(positionInfo.Volume(),2));
                orderProfits = positionInfo.Profit();
                totalCutProfits += orderProfits + positionInfo.Commission() + positionInfo.Swap();
                总累积金额 += positionInfo.Profit() + positionInfo.Commission() + positionInfo.Swap();
                break;
            }
        }
    }
}

void CloseWinningOrders()
{
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.Profit() > 0)
            {
                trade.PositionClose(positionInfo.Ticket());
                if(信息提醒开关) Alert(_Symbol+" 的利润为：" + DoubleToString(positionInfo.Profit(),2) + " 的盈利单子已经关闭！手数： "+DoubleToString(positionInfo.Volume(),2));
            }
        }
    }
}

int HowManyWinning(ENUM_POSITION_TYPE type)
{
    double orderProfits = 0;
    int number = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.PositionType() == type && (positionInfo.Profit()+positionInfo.Commission()+positionInfo.Swap())>=positionInfo.Volume()*盈利点位)
            {
                number++;
            }
        }
    }
    return number;
}

double GetBuyBiggerGap()
{
    double profitGap = 0;
    int buyNo = GetBuyOrderNumber();
    int sellNo = GetSellOrderNumber();
    int diffNo = (int)MathAbs(sellNo-buyNo);
    
    if(diffNo>3) profitGap = 600+100;
    if(diffNo>5) profitGap = 600+200;
    if(diffNo>7) profitGap = 600+300;
    if(diffNo>9) profitGap = 600+400;
    if(diffNo>10) profitGap = 600+460;
  
    if(profitGap<600) profitGap = 600;
    return profitGap;
}

double GetSellBiggerGap()
{
    double profitGap = 0;
    int buyNo = GetBuyOrderNumber();
    int sellNo = GetSellOrderNumber();
    int diffNo = (int)MathAbs(buyNo-sellNo);

    if(diffNo>3) profitGap = 600+100;
    if(diffNo>5) profitGap = 600+200;
    if(diffNo>7) profitGap = 600+300;
    if(diffNo>9) profitGap = 600+400;
    if(diffNo>10) profitGap = 600+460;
  
    if(profitGap<600) profitGap = 600;
    return profitGap;
}

ulong GetMatchTicketByType(ENUM_POSITION_TYPE type)
{
    ulong ticket = 0;
    ENUM_POSITION_TYPE typeTemp = POSITION_TYPE_BUY;
    if(type == POSITION_TYPE_BUY) typeTemp = POSITION_TYPE_SELL;
    if(type == POSITION_TYPE_SELL) typeTemp = POSITION_TYPE_BUY;
    double greatest = GetGreatestProfitByType(typeTemp);
    double orderProfitTemp = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Magic()==magicNo && positionInfo.Symbol()==_Symbol && positionInfo.PositionType()==type)
        {
            orderProfitTemp = positionInfo.Profit();
            if(orderProfitTemp<0 && MathAbs(orderProfitTemp)<greatest-2 && MathAbs(orderProfitTemp)>greatest-4)
            {
                ticket = positionInfo.Ticket();
                break;
            }
        }
    }
    return ticket;
}

ulong GetMatchTicketByTypeB(ENUM_POSITION_TYPE type, double matchProfit)
{
    ulong ticket = 0;
    double orderProfitTemp = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==type)
        {
            orderProfitTemp = positionInfo.Profit();
            if(orderProfitTemp<0 && MathAbs(orderProfitTemp)<matchProfit-2 && MathAbs(orderProfitTemp)>matchProfit-4)
            {
                ticket = positionInfo.Ticket();
                break;
            }
        }
    }
    return ticket;
}

void WalkThroughFromBuyToSell()
{
    double biggerGap = GetBuyBiggerGap();
    double orderProfitBuy = 0;
    double currentProfit = 0;
    ulong ticketBuy = 0;
    ulong ticketSell = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==POSITION_TYPE_BUY)
        {
            orderProfitBuy = positionInfo.Profit();
            currentProfit = biggerGap*positionInfo.Volume();
            if(orderProfitBuy>currentProfit)
            {
                ticketBuy = positionInfo.Ticket();
                ticketSell = GetMatchTicketByTypeB(POSITION_TYPE_SELL, orderProfitBuy);
                if(ticketBuy>0 && ticketSell>0) break;
            }
        }
    }
    if(ticketBuy>0 && ticketSell>0)
    {
        if(信息提醒开关) Alert(_Symbol + "'s BuyProfit: " + DoubleToString(GetOrderProfitByTicket(ticketBuy),2));
        if(信息提醒开关) Alert(_Symbol + "'s SellProfit: " + DoubleToString(GetOrderProfitByTicket(ticketSell),2));
        CloseOrderByTicket(ticketBuy);
        CloseOrderByTicket(ticketSell);
    }
}

void WalkThroughFromSellToBuy()
{
    double biggerGap = GetSellBiggerGap();
    double orderProfitSell = 0;
    double currentProfit = 0;
    ulong ticketSell = 0;
    ulong ticketBuy = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==POSITION_TYPE_SELL)
        {
            orderProfitSell = positionInfo.Profit();
            currentProfit = biggerGap*positionInfo.Volume();
            if(orderProfitSell>currentProfit)
            {
                ticketSell = positionInfo.Ticket();
                ticketBuy = GetMatchTicketByTypeB(POSITION_TYPE_BUY, orderProfitSell);
                if(ticketSell>0 && ticketBuy>0) break;
            }
        }
    }
    if(ticketSell>0 && ticketBuy>0)
    {
        if(信息提醒开关) Alert(_Symbol + "'s SellProfit: " + DoubleToString(GetOrderProfitByTicket(ticketSell),2));
        if(信息提醒开关) Alert(_Symbol + "'s BuyProfit: " + DoubleToString(GetOrderProfitByTicket(ticketBuy),2));
        CloseOrderByTicket(ticketSell);
        CloseOrderByTicket(ticketBuy);
    }
}

double GetOrderProfitByTicket(ulong ticket)
{
    double orderProfit = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo)
        {
            if(positionInfo.Ticket() == ticket)
            {
                orderProfit = positionInfo.Profit();
                break;
            }
        }
    }
    return orderProfit;
}

bool IfReachIntervalBuy(double interval)
{
    bool reach = false;
    double ask = SymbolInfoDouble(_Symbol,SYMBOL_ASK);
    double below = GetNearestBelow(POSITION_TYPE_BUY, ask);
    double above = GetNearestAbove(POSITION_TYPE_BUY, ask);
    double nearestBelow = MathAbs(ask-below)/_Point;
    double nearestAbove = MathAbs(ask-above)/_Point;
    if(ask>GetLowestPrice((int)POSITION_TYPE_BUY) && ask<GetHighestPrice((int)POSITION_TYPE_BUY))
    {
        if(nearestBelow>interval && nearestAbove>interval)
            reach = true;
    }
    if(ask < GetLowestPrice((int)POSITION_TYPE_BUY) && (GetLowestPrice((int)POSITION_TYPE_BUY)-ask)/_Point > interval)
        reach = true;
    if(ask > GetHighestPrice((int)POSITION_TYPE_BUY) && (ask - GetHighestPrice((int)POSITION_TYPE_BUY))/_Point > interval)
        reach = true;
    return reach;
}

bool IfReachIntervalSell(double interval)
{
    bool reach = false;
    double bid = SymbolInfoDouble(_Symbol,SYMBOL_BID);
    double below = GetNearestBelow(POSITION_TYPE_SELL, bid);
    double above = GetNearestAbove(POSITION_TYPE_SELL, bid);
    double nearestBelow = MathAbs(bid-below)/_Point;
    double nearestAbove = MathAbs(bid-above)/_Point;
    if(bid>GetLowestPrice((int)POSITION_TYPE_SELL) && bid<GetHighestPrice((int)POSITION_TYPE_SELL))
    {
        if(nearestBelow>interval && nearestAbove>interval)
            reach = true;
    }
    if(bid < GetLowestPrice((int)POSITION_TYPE_SELL) && (GetLowestPrice((int)POSITION_TYPE_SELL)-bid)/_Point > interval)
        reach = true;
    if(bid > GetHighestPrice((int)POSITION_TYPE_SELL) && (bid - GetHighestPrice((int)POSITION_TYPE_SELL))/_Point > interval)
        reach = true;
    return reach;
}

double GetNearestBelow(ENUM_POSITION_TYPE type, double AskorBid)
{
    double nearestBelow = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==type)
        {
            if(positionInfo.PriceOpen()<=AskorBid && positionInfo.PriceOpen()>nearestBelow)
            {
                nearestBelow = positionInfo.PriceOpen();
            }
        }
    }
    return nearestBelow;
}

double GetNearestAbove(ENUM_POSITION_TYPE type, double AskorBid)
{
    double nearestAbove = 1000000;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==type)
        {
            if(positionInfo.PriceOpen()>=AskorBid && positionInfo.PriceOpen()<nearestAbove)
            {
                nearestAbove = positionInfo.PriceOpen();
            }
        }
    }
    return nearestAbove;
}

void BusyPending()
{
    while(!MQLInfoInteger(MQL_TRADE_ALLOWED)) Sleep(100);
}

void ErrorReport(string a)
{
    int t=GetLastError();
    string 报警;
    if(t!=0)
    {
        报警 = "错误代码:" + IntegerToString(t);
        Print(报警);
    }
}

double GetMakeLotsBuySell(int orderNo)
{
    double lot = 起步手数;
    lot = (orderNo/分段系数+1)*起步手数;
    if(lot >= MaxLot)
        lot = MaxLot;
    return lot;
}

double GetLotsToMakeByType(ENUM_POSITION_TYPE type, double step)
{
    int orderNo = GetOrderNumberByType(type);
    double lot = orderNo*step + step;
    if(lot<起步手数)
        lot = 起步手数;
    if(lot >= MaxLot)
        lot = MaxLot;
    return lot;
}

int GetOrderNumberByType(ENUM_POSITION_TYPE type)
{
    int orderNumber = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Magic()==magicNo && positionInfo.Symbol()==_Symbol)
        {
            if(positionInfo.PositionType() == type)
            {
                orderNumber++;
            }
        }
    }
    return orderNumber;
}

double GetOrderLotsByType(ENUM_POSITION_TYPE type)
{
    double orderLots = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Magic()==magicNo && positionInfo.Symbol()==_Symbol)
        {
            if(positionInfo.PositionType() == type)
            {
                orderLots += positionInfo.Volume();
            }
        }
    }
    return orderLots;
}

double GetHistoryTotalLots()
{
    double totalLots = 0;
    datetime from = TimeCurrent() - PeriodSeconds(PERIOD_D1) * 30;
    datetime to = TimeCurrent();
    
    if(HistorySelect(from, to))
    {
        for(int i=HistoryDealsTotal()-1;i>=0;i--)
        {
            ulong dealTicket = HistoryDealGetTicket(i);
            if(dealTicket > 0)
            {
                if(HistoryDealGetString(dealTicket, DEAL_SYMBOL) == _Symbol && 
                   HistoryDealGetInteger(dealTicket, DEAL_MAGIC) == magicNo)
                {
                    ENUM_DEAL_TYPE dealType = (ENUM_DEAL_TYPE)HistoryDealGetInteger(dealTicket, DEAL_TYPE);
                    if(dealType == DEAL_TYPE_BUY || dealType == DEAL_TYPE_SELL)
                    {
                        totalLots += HistoryDealGetDouble(dealTicket, DEAL_VOLUME);
                    }
                }
            }
        }
    }
    return totalLots;
}

double GetClosedLotsByToday()
{
    double totalLots = 0;
    MqlDateTime dt;
    TimeCurrent(dt);
    datetime dayStart = StringToTime(IntegerToString(dt.year)+"."+IntegerToString(dt.mon)+"."+IntegerToString(dt.day)+" 00:00:00");
    
    if(HistorySelect(dayStart, TimeCurrent()))
    {
        for(int i=HistoryDealsTotal()-1;i>=0;i--)
        {
            ulong dealTicket = HistoryDealGetTicket(i);
            if(dealTicket > 0)
            {
                if(HistoryDealGetString(dealTicket, DEAL_SYMBOL) == _Symbol)
                {
                    ENUM_DEAL_TYPE dealType = (ENUM_DEAL_TYPE)HistoryDealGetInteger(dealTicket, DEAL_TYPE);
                    if(dealType == DEAL_TYPE_BUY || dealType == DEAL_TYPE_SELL)
                    {
                        totalLots += HistoryDealGetDouble(dealTicket, DEAL_VOLUME);
                    }
                }
            }
        }
    }
    return totalLots;
}

bool 是否在不做单的时间段()
{
    MqlDateTime dt;
    TimeLocal(dt);
    int localHour = dt.hour;
    if(localHour==不做单小时一 || localHour==不做单小时二 || localHour==不做单小时三 || localHour==不做单小时四 ||
    localHour==不做单小时五 || localHour==不做单小时六 || localHour==不做单小时七 || localHour==不做单小时八 ||
    localHour==不做单小时九 || localHour==不做单小时十 || localHour==不做单小时十一 || localHour==不做单小时十二 ||
    localHour==不做单小时十三 || localHour==不做单小时十四 || localHour==不做单小时十五 || localHour==不做单小时十六)
    {
        return true;
    }
    return false;
}

double GetBuyLimitTakeProfit()
{
    double takeProfit = 0;
    for(int i=OrdersTotal()-1;i>=0;i--)
    {
        if(orderInfo.SelectByIndex(i) && orderInfo.Symbol()==_Symbol && orderInfo.Magic()==888 && orderInfo.OrderType()==ORDER_TYPE_BUY_LIMIT)
        {
            takeProfit = orderInfo.TakeProfit();
            break;
        }
    }
    return takeProfit;
}

bool 是否可以进行交叉平仓(ENUM_POSITION_TYPE type, int gap)
{
    int count = 0;
    double profitTotal = 0;
    double lotTotal = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==type)
        {
            count++;
            if(count==1)
            {
                profitTotal = positionInfo.Profit();
                lotTotal = positionInfo.Volume();
            }
            if(count==gap+2)
            {
                profitTotal = profitTotal + positionInfo.Profit();
                lotTotal = lotTotal + positionInfo.Volume();
                if(profitTotal/lotTotal>=交叉出场两单盈利点位)
                {
                    return true;
                }
            }
        }
    }
    return false;
}

void 关闭最后和中间单(ENUM_POSITION_TYPE type, int gap)
{
    double orderProfits = 0;
    int count = 0;
    int countCloseOrder = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==type)
        {
            count++;
            if(count==1 || count==gap+2)
            {
                trade.PositionClose(positionInfo.Ticket());
                orderProfits = positionInfo.Profit();
                if(信息提醒开关) Alert(_Symbol+" 盈利的单已经关闭！ 手数: "+DoubleToString(positionInfo.Volume(),2) + "利润: " + DoubleToString(orderProfits,2));
                totalCutProfits += positionInfo.Profit() + positionInfo.Commission() + positionInfo.Swap();
                总累积金额 += positionInfo.Profit() + positionInfo.Commission() + positionInfo.Swap();
                countCloseOrder++;
                if(countCloseOrder==2) break;
            }
        }
    }
}

double CheckIfTakeProfitIsZero(ENUM_POSITION_TYPE type)
{
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Magic()==magicNo && positionInfo.Symbol()==_Symbol && positionInfo.PositionType() == type)
        {
            if(positionInfo.TakeProfit() == 0)
            {
                return 0;
            }else
            {
                return positionInfo.TakeProfit();
            }
        }
    }
    return 0;
}

bool CheckIfStopLossIsZero(ENUM_POSITION_TYPE type)
{
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Magic()==magicNo && positionInfo.Symbol()==_Symbol && positionInfo.PositionType() == type)
        {
            if(positionInfo.StopLoss() == 0)
            {
                return true;
            }
        }
    }
    return false;
}

void ModifyTakeProfitValue(ENUM_POSITION_TYPE type, double modifyValue)
{
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.PositionType()==type)
        {
            trade.PositionModify(positionInfo.Ticket(), positionInfo.StopLoss(), modifyValue);
            if(信息提醒开关) Alert(_Symbol + " 单子的止盈价位修改成功! 手数:" + DoubleToString(positionInfo.Volume(),2) + "；止盈价位：" + DoubleToString(modifyValue,_Digits));
        }
    }
}

void ModifyStopLossValue(ENUM_POSITION_TYPE type, double modifyValue)
{
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.PositionType()==type)
        {
            trade.PositionModify(positionInfo.Ticket(), modifyValue, positionInfo.TakeProfit());
            if(信息提醒开关) Alert(_Symbol + " 单子的止损价位修改成功! 手数:" + DoubleToString(positionInfo.Volume(),2) + "；止损价位：" + DoubleToString(modifyValue,_Digits));
        }
    }
}

double 计算所有买单出场平均止盈价位()
{
    double takeProfitPrice = 0;
    double buyLots_local = GetOrderLotsBuy();
    double profitsBuy_local = RunningProfitsByType(POSITION_TYPE_BUY);
    double targetDollars = buyLots_local*超过七单后的平均出场点位+MathAbs(profitsBuy_local);
    if(_Digits==3) targetDollars = targetDollars*10;
    double bid = SymbolInfoDouble(_Symbol,SYMBOL_BID);
    takeProfitPrice = bid + NormalizeDouble(targetDollars/buyLots_local*_Point,_Digits);
    return takeProfitPrice;
}

double 计算所有卖单出场平均止盈价位()
{ 
    double takeProfitPrice = 0;
    double sellLots_local = GetOrderLotsSell();
    double profitsSell_local = RunningProfitsByType(POSITION_TYPE_SELL);
    double targetDollars = sellLots_local*超过七单后的平均出场点位+MathAbs(profitsSell_local);
    if(_Digits==3) targetDollars = targetDollars*10;
    double ask = SymbolInfoDouble(_Symbol,SYMBOL_ASK);
    takeProfitPrice = ask - NormalizeDouble(targetDollars/sellLots_local*_Point,_Digits);
    return takeProfitPrice;
}

void SetBuyOrderToCloseWithProfit()
{
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==POSITION_TYPE_BUY)
        {
            if(positionInfo.StopLoss()!=lowPrice && positionInfo.Profit()+positionInfo.Commission()+positionInfo.Swap()>(盈利点位*回头启动系数)*positionInfo.Volume())
            {
                trade.PositionModify(positionInfo.Ticket(), lowPrice, positionInfo.TakeProfit());
                if(信息提醒开关) Alert(_Symbol+" 的买单修改成功！ ");
            }
        }
    }
}

void SetSellOrderToCloseWithProfit()
{
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==POSITION_TYPE_SELL)
        {
            if(positionInfo.StopLoss()!=highPrice && positionInfo.Profit()+positionInfo.Commission()+positionInfo.Swap()>(盈利点位*回头启动系数)*positionInfo.Volume())
            {
                trade.PositionModify(positionInfo.Ticket(), highPrice, positionInfo.TakeProfit());
                if(信息提醒开关) Alert(_Symbol+" 的卖单修改成功！ ");
            }
        }
    }
}

void CloseProfitBuyOrderAfterAboveProfit()
{
    double orderProfits = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType() == POSITION_TYPE_BUY)
        {
            orderProfits = positionInfo.Profit()+positionInfo.Commission()+positionInfo.Swap();
            if(positionInfo.StopLoss()==lowPrice && orderProfits>positionInfo.Volume()*盈利点位*0.3 && orderProfits<=positionInfo.Volume()*盈利点位)
            {
                BusyPending();
                trade.PositionClose(positionInfo.Ticket());
                if(信息提醒开关) Alert(_Symbol+" 盈利的买单已经关闭！ 手数: "+DoubleToString(positionInfo.Volume(),2) + "利润: " + DoubleToString(orderProfits,2));
                totalCutProfits += positionInfo.Profit() + positionInfo.Commission() + positionInfo.Swap();
                总累积金额 += positionInfo.Profit() + positionInfo.Commission() + positionInfo.Swap();
                当天盈利手数 += positionInfo.Volume();
                总盈利手数 += positionInfo.Volume();
                GlobalVariableSet("globalTotal",总盈利手数);
                break;
            }
        }
    }
}

void CloseProfitSellOrderAfterAboveProfit()
{
    double orderProfits = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType() == POSITION_TYPE_SELL)
        {
            orderProfits = positionInfo.Profit()+positionInfo.Commission()+positionInfo.Swap();
            if(positionInfo.StopLoss()==highPrice && orderProfits>positionInfo.Volume()*盈利点位*0.3 && orderProfits<=positionInfo.Volume()*盈利点位)
            {
                BusyPending();
                trade.PositionClose(positionInfo.Ticket());
                if(信息提醒开关) Alert(_Symbol+" 盈利的卖单已经关闭！ 手数: "+DoubleToString(positionInfo.Volume(),2) + "利润: " + DoubleToString(orderProfits,2));
                totalCutProfits += positionInfo.Profit() + positionInfo.Commission() + positionInfo.Swap();
                总累积金额 += positionInfo.Profit() + positionInfo.Commission() + positionInfo.Swap();
                当天盈利手数 += positionInfo.Volume();
                总盈利手数 += positionInfo.Volume();
                GlobalVariableSet("globalTotal",总盈利手数);
                if(positionInfo.PositionType()==POSITION_TYPE_BUY){
                    多单累积 += positionInfo.Volume();
                }
                if(positionInfo.PositionType()==POSITION_TYPE_SELL){
                    空单累积 += positionInfo.Volume();
                }
                break;
            }
        }
    }
}

void ModifyBuyOrder()
{
    double ask = SymbolInfoDouble(_Symbol,SYMBOL_ASK);
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==POSITION_TYPE_BUY)
        {
            if(positionInfo.StopLoss()==0 && ask-positionInfo.PriceOpen()>(盈利点位+20)*_Point)
            {
                trade.PositionModify(positionInfo.Ticket(), 0, positionInfo.PriceOpen()+盈利点位*_Point);
                if(信息提醒开关) Alert(_Symbol + " 的买单修改成功！ ");
            }
        }
    }
}

void MakeUpModifyBuyOrder()
{
    double dianWei = 0;
    double ask = SymbolInfoDouble(_Symbol,SYMBOL_ASK);
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==POSITION_TYPE_BUY)
        {
            if(positionInfo.StopLoss()>0 && ask-positionInfo.PriceOpen()>(盈利点位*2)*_Point && positionInfo.Volume()*盈利点位+positionInfo.Commission()+positionInfo.Swap()<positionInfo.Volume()*盈利点位)
            {
                dianWei = (positionInfo.Volume()*盈利点位+positionInfo.Commission()+positionInfo.Swap()+positionInfo.Volume()*盈利点位)/positionInfo.Volume();
                trade.PositionModify(positionInfo.Ticket(), 0, positionInfo.PriceOpen()+dianWei);
                if(信息提醒开关) Alert(_Symbol + " 的买单修改成功！ ");
            }
        }
    }
}

void MakeFirstStopBuy()
{
    string note = "Buy: ";
    lotBuy = GetMakeLotsBuySell(GetAllOrderNumber());
    double ask = SymbolInfoDouble(_Symbol,SYMBOL_ASK);
    double price = ask + (起步点位+平台止损位)*_Point;
    trade.BuyStop(lotBuy, price, _Symbol, 0, 0, ORDER_TIME_GTC, 0, note);
    if(信息提醒开关) Alert("首个BuyStop挂单成功！");
}

void MakeFirstStopSell()
{
    string note = "Sell: ";
    lotSell = GetMakeLotsBuySell(GetAllOrderNumber());
    double bid = SymbolInfoDouble(_Symbol,SYMBOL_BID);
    double price = bid - (起步点位+平台止损位)*_Point;
    trade.SellStop(lotSell, price, _Symbol, 0, 0, ORDER_TIME_GTC, 0, note);
    if(信息提醒开关) Alert("首个SellStop挂单成功！");
}

void MakeStopBuy(double lot, double openPrice)
{
    string note = "Buy: ";
    trade.BuyStop(lot, openPrice, _Symbol, 0, 0, ORDER_TIME_GTC, 0, note);
    if(信息提醒开关) Alert("追单的BuyStop挂单成功！");
}

void MakeStopSell(double lot, double openPrice)
{
    string note = "Sell: ";
    trade.SellStop(lot, openPrice, _Symbol, 0, 0, ORDER_TIME_GTC, 0, note);
    if(信息提醒开关) Alert("追单的SellStop挂单成功！");
}

bool IfReachIntervalBuyNew(double interval)
{
    bool canBuy = true;
    double inteval_local = 0;
    double openPrice = 0;
    double guaDanPrice = 0;
    double ask = SymbolInfoDouble(_Symbol,SYMBOL_ASK);
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==POSITION_TYPE_BUY)
        {
            openPrice = positionInfo.PriceOpen();
            guaDanPrice = ask+隔开点位追单*_Point;
            inteval_local = MathAbs(openPrice-guaDanPrice);
            if(inteval_local<=interval*_Point)
            {
                canBuy = false;
                break;
            }
        }
    }
    return canBuy;
}

bool IfReachIntervalSellNew(double interval)
{
    bool canSell = true;
    double inteval_local = 0;
    double openPrice = 0;
    double guaDanPrice = 0;
    double bid = SymbolInfoDouble(_Symbol,SYMBOL_BID);
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==POSITION_TYPE_SELL)
        {
            openPrice = positionInfo.PriceOpen();
            guaDanPrice = bid-隔开点位追单*_Point;
            inteval_local = MathAbs(openPrice-guaDanPrice);
            if(inteval_local<=interval*_Point)
            {
                canSell = false;
                break;
            }
        }
    }
    return canSell;
}

bool IfReachIntervalGeneral(ENUM_POSITION_TYPE type, double checkPrice)
{
    bool notReach = true;
    double inteval_local = 0;
    double openPrice = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==type)
        {
            openPrice = positionInfo.PriceOpen();
            inteval_local = MathAbs(openPrice-checkPrice);
            if(inteval_local<BaseInterval*_Point)
            {
                notReach = false;
                break;
            }
        }
    }
    return notReach;
}

void ModifyBuyTrailing()
{
    double ask = SymbolInfoDouble(_Symbol,SYMBOL_ASK);
    for(int i=OrdersTotal()-1;i>=0;i--)
    {
        if(orderInfo.SelectByIndex(i) && orderInfo.Symbol()==_Symbol && orderInfo.OrderType()==ORDER_TYPE_BUY_STOP)
        {
            if(orderInfo.PriceOpen()-ask>=(隔开点位追单+5)*_Point)
            {
                if(IfReachIntervalGeneral(POSITION_TYPE_BUY, ask+隔开点位追单*_Point)==true)
                {
                    trade.OrderModify(orderInfo.Ticket(), ask+隔开点位追单*_Point, 0, 0, ORDER_TIME_GTC, 0);
                    if(信息提醒开关) Alert(_Symbol + " 的买单的开盘价修改成功!");
                }
            }
        }
    }
}

void ModifySellTrailing()
{
    double bid = SymbolInfoDouble(_Symbol,SYMBOL_BID);
    for(int i=OrdersTotal()-1;i>=0;i--)
    {
        if(orderInfo.SelectByIndex(i) && orderInfo.Symbol()==_Symbol && orderInfo.OrderType()==ORDER_TYPE_SELL_STOP)
        {
            if(bid-orderInfo.PriceOpen()>=(隔开点位追单+5)*_Point)
            {
                if(IfReachIntervalGeneral(POSITION_TYPE_SELL, bid-隔开点位追单*_Point)==true)
                {
                    trade.OrderModify(orderInfo.Ticket(), bid-隔开点位追单*_Point, 0, 0, ORDER_TIME_GTC, 0);
                    if(信息提醒开关) Alert(_Symbol + " 的卖单的开盘价修改成功!");
                }
            }
        }
    }
}

bool DeleteOrderByType(ENUM_ORDER_TYPE type)
{
    bool deleted = false;
    for(int i=OrdersTotal()-1;i>=0;i--)
    {
        if(orderInfo.SelectByIndex(i) && orderInfo.Symbol()==_Symbol)
        {
            if(orderInfo.OrderType()==type)
            {
                BusyPending();
                trade.OrderDelete(orderInfo.Ticket());
                if(信息提醒开关) Alert(_Symbol+" 挂单已经关闭！ ");
                deleted = true;
            }
        }
    }
    return deleted;
}

bool IfDeleteStopBuy()
{
    bool reach = true;
    double openPrice = GetOpenPriceByType(ORDER_TYPE_BUY_STOP);
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==POSITION_TYPE_BUY)
        {
            if(MathAbs(positionInfo.PriceOpen()-openPrice)/_Point<BaseInterval)
            {
                reach = false;
                break;
            }
        }
    }
    return reach;
}

bool IfNeedDeleteStopSell()
{
    bool canDelete = false;
    int sellStopNumber = GetOrderNumberByType(ORDER_TYPE_SELL_STOP);
    double sellStopPrice = GetOpenPriceByType(ORDER_TYPE_SELL_STOP);
    double bid = SymbolInfoDouble(_Symbol,SYMBOL_BID);
    
    if(sellStopNumber>0 && sellStopPrice > 0 && bid > sellStopPrice && bid-sellStopPrice>点位去推出追单*_Point)
    {
        canDelete = true;
        if(信息提醒开关) Alert("sellStopPrice单拉开160点，删除SellStop！");
    }
    return canDelete;
}

bool IfNeedDeleteStopBuy()
{
    bool canDelete = false;
    int buyStopNumber = GetOrderNumberByType(ORDER_TYPE_BUY_STOP);
    double buyStopPrice = GetOpenPriceByType(ORDER_TYPE_BUY_STOP);
    double ask = SymbolInfoDouble(_Symbol,SYMBOL_ASK);
    
    if(buyStopNumber>0 && buyStopPrice-ask>点位去推出追单*_Point)
    {
        canDelete = true;
        if(信息提醒开关) Alert("BuyStop单拉开160点，删除BuyStop！");
    }
    return canDelete;
}

double GetOpenPriceByType(ENUM_ORDER_TYPE type)
{
    double openPrice = 0;
    for(int i=OrdersTotal()-1;i>=0;i--)
    {
        if(orderInfo.SelectByIndex(i) && orderInfo.Symbol()==_Symbol && orderInfo.Magic()==magicNo && orderInfo.OrderType()==type)
        {
            openPrice = orderInfo.PriceOpen();
            break;
        }
    }
    return openPrice;
}

int GetOrderNumberByType(ENUM_ORDER_TYPE type)
{
    int orderNumber = 0;
    for(int i=OrdersTotal()-1;i>=0;i--)
    {
        if(orderInfo.SelectByIndex(i) && orderInfo.Symbol()==_Symbol && orderInfo.Magic()==magicNo)
        {
            if(orderInfo.OrderType() == type)
            {
                orderNumber++;
            }
        }
    }
    return orderNumber;
}

void SetStopLossPrice_notClose_sell(int sellNumber)
{
    if(sellNumber == 0)
    {
        ulong ticket = GetTicketFromLowestSellPrice();
        if(ticket>0 && positionInfo.SelectByTicket(ticket))
        {
            trade.PositionModify(ticket, highPrice_notClose, positionInfo.TakeProfit());
        }
    }
    if(sellNumber > 0)
    {
        if(IfReachIntervalSell_forNotClose(BaseInterval*3.3)==true)
        {
            ulong ticket = GetTicketFromLowestSellPrice();
            if(ticket>0 && positionInfo.SelectByTicket((ulong)ticket))
            {
                trade.PositionModify(ticket, highPrice_notClose, positionInfo.TakeProfit());
            }
        }
    }
}

void SetStopLossPrice_notClose_buy(int buyNumber)
{
    if(buyNumber == 0)
    {
        ulong ticket = GetTicketFromHighestBuyPrice();
        if(ticket>0 && positionInfo.SelectByTicket(ticket))
        {
            trade.PositionModify(ticket, lowPrice_notClose, positionInfo.TakeProfit());
        }
    }
    if(buyNumber > 0)
    {
        if(IfReachIntervalBuy_forNotClose(BaseInterval*3.3)==true)
        {
            ulong ticket = GetTicketFromHighestBuyPrice();
            if(ticket>0 && positionInfo.SelectByTicket(ticket))
            {
                trade.PositionModify(ticket, lowPrice_notClose, positionInfo.TakeProfit());
            }
        }
    }
}

bool IfReachIntervalSell_forNotClose(double interval)
{
    bool canSell = true;
    double inteval_local = 0;
    double openPrice = 0;
    double sellLowestPrice = GetLowestSellPrice();
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==POSITION_TYPE_SELL)
        {
            if(positionInfo.StopLoss()==highPrice_notClose)
            {
                openPrice = positionInfo.PriceOpen();
                inteval_local = MathAbs(openPrice-sellLowestPrice);
                if(inteval_local<=interval*_Point)
                {
                    canSell = false;
                    break;
                }
            }
        }
    }
    return canSell;
}

bool IfReachIntervalBuy_forNotClose(double interval)
{
    bool canBuy = true;
    double inteval_local = 0;
    double openPrice = 0;
    double buyHighestPrice = GetHighestBuyPrice();
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==POSITION_TYPE_BUY)
        {
            if(positionInfo.StopLoss()==lowPrice_notClose)
            {
                openPrice = positionInfo.PriceOpen();
                inteval_local = MathAbs(openPrice-buyHighestPrice);
                if(inteval_local<=interval*_Point)
                {
                    canBuy = false;
                    break;
                }
            }
        }
    }
    return canBuy;
}

void 把买单变成网格单()
{
    int webBuyNo = GetWebBuyOrderNumber();
    int sellNo = GetSellOrderNumber();
    int buyNo = GetBuyOrderNumber();
    double buyLatestStopLoss = GetLatestStopLossByType(POSITION_TYPE_BUY);
    
    ulong latestBuyTicket = GetLatestTicketByType(POSITION_TYPE_BUY);
    double latestBuyPrice = GetLatestPriceByType(POSITION_TYPE_BUY);

    if(buyLatestStopLoss != lowPrice_notClose)
    {
        if(buyNo==1 || 网格买单是否隔开一定距离(网格点位, latestBuyPrice))
        {
            if(latestBuyTicket>0 && positionInfo.SelectByTicket(latestBuyTicket))
            {
                trade.PositionModify(latestBuyTicket, lowPrice_notClose, positionInfo.TakeProfit());
            }
        }
    }
}

void 把卖单变成网格单()
{
    int webSellNo = GetWebSellOrderNumber();
    int buyNo = GetBuyOrderNumber();
    int sellNo = GetSellOrderNumber();
    double sellLatestStopLoss = GetLatestStopLossByType(POSITION_TYPE_SELL);
    
    ulong latestSellTicket = GetLatestTicketByType(POSITION_TYPE_SELL);
    double latestSellPrice = GetLatestPriceByType(POSITION_TYPE_SELL);
    
    if(sellLatestStopLoss != highPrice_notClose)
    {
        if(sellNo==1 || 网格卖单是否隔开一定距离(网格点位, latestSellPrice))
        {
            if(latestSellTicket>0 && positionInfo.SelectByTicket(latestSellTicket))
            {
                trade.PositionModify(latestSellTicket, highPrice_notClose, positionInfo.TakeProfit());
            }
        }
    }
}

bool 网格买单是否隔开一定距离(double interval, double latestPrice)
{
    bool canBuy = true;
    double interval_local = 0;
    double openPrice = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==POSITION_TYPE_BUY && positionInfo.StopLoss()==lowPrice_notClose)
        {
            openPrice = positionInfo.PriceOpen();
            interval_local = MathAbs(openPrice-latestPrice);
            if(interval_local<=interval*_Point)
            {
                return false;
            }
        }
    }
    return canBuy;
}

bool 网格卖单是否隔开一定距离(double interval, double latestPrice)
{
    bool canSell = true;
    double interval_local = 0;
    double openPrice = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Symbol()==_Symbol && positionInfo.Magic()==magicNo && positionInfo.PositionType()==POSITION_TYPE_SELL && positionInfo.StopLoss()==highPrice_notClose)
        {
            openPrice = positionInfo.PriceOpen();
            interval_local = MathAbs(openPrice-latestPrice);
            if(interval_local<=interval*_Point)
            {
                return false;
            }
        }
    }
    return canSell;
}

void CloseFloorCeilingOrderBuy()
{
    double greatestProfit = GetGreatestProfitByType(POSITION_TYPE_BUY);
    
    if(lossNumberBuy > lossNumberSell && greatestProfit > 2)
    {
        double greatestLoss = GetGreatestLossByType(POSITION_TYPE_BUY);
        if(greatestLoss+greatestProfit > 1)
        {
            ulong lossTicket = GetGreatestLossTicketByType(POSITION_TYPE_BUY);
            ulong profitTicket = GetGreatestProfitTicketByType(POSITION_TYPE_BUY);
            CloseOrderByTicket(lossTicket);
            CloseOrderByTicket(profitTicket);
        }
    }
}

void HandleFallingSideBuy()
{   
    if(lossNumberBuy < lossNumberSell)
    {
    }
}

void CloseFloorCeilingOrderSell()
{
    double greatestProfit = GetGreatestProfitByType(POSITION_TYPE_SELL);
    
    if(lossNumberSell > lossNumberBuy && greatestProfit > 2)
    {
        double greatestLoss = GetGreatestLossByType(POSITION_TYPE_SELL);
        if(greatestLoss+greatestProfit > 1)
        {
            ulong lossTicket = GetGreatestLossTicketByType(POSITION_TYPE_SELL);
            ulong profitTicket = GetGreatestProfitTicketByType(POSITION_TYPE_SELL);
            CloseOrderByTicket(lossTicket);
            CloseOrderByTicket(profitTicket);
        }
    }
}

int GetLossOrderNumberByType(ENUM_POSITION_TYPE type)
{
    int orderNumber = 0;
    for(int i=PositionsTotal()-1;i>=0;i--)
    {
        if(positionInfo.SelectByIndex(i) && positionInfo.Magic()==magicNo && positionInfo.Symbol()==_Symbol)
        {
            if(positionInfo.PositionType() == type && positionInfo.Profit() < 0)
            {
                orderNumber++;
            }
        }
    }
    return orderNumber;
}

void 关闭买单中负一()
{
    if(GetGreatestLossByType(POSITION_TYPE_BUY) < -1)
    {
        int rightTicket = -1;
        datetime from = TimeCurrent() - PeriodSeconds(PERIOD_D1) * 7;
        if(HistorySelect(from, TimeCurrent()))
        {
            for(int i=HistoryDealsTotal()-1;i>=0;i--)
            {
                ulong dealTicket = HistoryDealGetTicket(i);
                if(dealTicket > 0)
                {
                    if(HistoryDealGetString(dealTicket, DEAL_SYMBOL) == _Symbol && HistoryDealGetInteger(dealTicket, DEAL_TYPE) == DEAL_TYPE_BUY)
                    {
                        if(HistoryDealGetDouble(dealTicket, DEAL_PROFIT) > 2)
                        {
                            rightTicket = (int)dealTicket;
                            break;
                        }
                    }
                }
            }
        }
        CloseOrderByTicket(rightTicket);
        CloseOrderByTicket(GetGreatestLossTicketByType(POSITION_TYPE_BUY));
    }
}

void 关闭卖单中负一()
{
    if(GetGreatestLossByType(POSITION_TYPE_SELL) < -1)
    {
        int rightTicket = -1;
        datetime from = TimeCurrent() - PeriodSeconds(PERIOD_D1) * 7;
        if(HistorySelect(from, TimeCurrent()))
        {
            for(int i=HistoryDealsTotal()-1;i>=0;i--)
            {
                ulong dealTicket = HistoryDealGetTicket(i);
                if(dealTicket > 0)
                {
                    if(HistoryDealGetString(dealTicket, DEAL_SYMBOL) == _Symbol && HistoryDealGetInteger(dealTicket, DEAL_TYPE) == DEAL_TYPE_SELL)
                    {
                        if(HistoryDealGetDouble(dealTicket, DEAL_PROFIT) > 2)
                        {
                            rightTicket = (int)dealTicket;
                            break;
                        }
                    }
                }
            }
        }
        CloseOrderByTicket(rightTicket);
        CloseOrderByTicket(GetGreatestLossTicketByType(POSITION_TYPE_SELL));
    }
}

double GetTargetProfitToCloseByType(ENUM_POSITION_TYPE type)
{
    double targetProfit = 10;
    targetProfit = GetOrderLotsByType(type)*100;
    targetProfit = NormalizeDouble(targetProfit,2);
    if(targetProfit==0)
        targetProfit = 起步手数*100;
    if(targetProfit>1000)
        targetProfit = 100;
    return targetProfit;
}

void CreateAllLabels()
{
    多单累积 = 0;
    空单累积 = 0;
    label_YDISTANCE = 10 + 10 / 2;
    Creat_Label_Balance();
    label_YDISTANCE = label_YDISTANCE + 10 * 2;
    Creat_Label_Equity();
    label_YDISTANCE = label_YDISTANCE + 10 * 2;
    Creat_Label_FreeMargin();
    label_YDISTANCE = label_YDISTANCE + 10 * 2;
    Creat_Label_ProfitB();
    label_YDISTANCE = label_YDISTANCE + 10 * 2;
    Creat_Label_ProfitS();
    label_YDISTANCE = label_YDISTANCE + 10 * 2;
    Creat_Label_Profit();
    label_YDISTANCE = label_YDISTANCE + 10 * 3;
    
    Creat_Label_Spread();   
    Creat_Label_MarginLevel();
    Creat_Label_BuyOrderLots();
    Creat_Label_SellOrderLots();
    Creat_Label_PendingLoss();
    Creat_Label_LowestEquity();
}

void SetAllLabelsTextAndColor()
{
    ObjectSetString(0, "Balance", OBJPROP_TEXT, "余额 " + DoubleToString(AccountInfoDouble(ACCOUNT_BALANCE), 2));
    ObjectSetInteger(0, "Balance", OBJPROP_COLOR, clrWhite);
    ObjectSetInteger(0, "Balance", OBJPROP_FONTSIZE, 10);
    
    ObjectSetString(0, "Equity", OBJPROP_TEXT, "净值 " + DoubleToString(AccountInfoDouble(ACCOUNT_EQUITY), 2));
    ObjectSetInteger(0, "Equity", OBJPROP_COLOR, clrWhite);
    ObjectSetInteger(0, "Equity", OBJPROP_FONTSIZE, 10);
    
    ObjectSetString(0, "FreeMargin", OBJPROP_TEXT, "可用保证金 " + DoubleToString(AccountInfoDouble(ACCOUNT_MARGIN_FREE), 2));
    ObjectSetInteger(0, "FreeMargin", OBJPROP_COLOR, clrWhite);
    ObjectSetInteger(0, "FreeMargin", OBJPROP_FONTSIZE, 10);

    多单盈亏 = RunningProfitsByType(POSITION_TYPE_BUY);
    空单盈亏 = RunningProfitsByType(POSITION_TYPE_SELL);
    多单手数 = GetOrderLotsByType(POSITION_TYPE_BUY);
    空单手数 = GetOrderLotsByType(POSITION_TYPE_SELL);
    多单单数 = GetOrderNumberByType(POSITION_TYPE_BUY);
    空单单数 = GetOrderNumberByType(POSITION_TYPE_SELL);
    总盈亏 = 多单盈亏 + 空单盈亏;
    
    if(多单手数 > 0.0)
    {
        if(多单盈亏 > 0.0)
        {
            颜色1 = clrRed;
        }
        else
        {
            颜色1 = clrLime;
        }
        ObjectSetString(0, "ProfitB", OBJPROP_TEXT, "Buy " + IntegerToString(多单单数) + "单 , " + DoubleToString(多单手数, 2) + "手,  盈亏= " + DoubleToString(多单盈亏, 2));
        ObjectSetInteger(0, "ProfitB", OBJPROP_COLOR, 颜色1);
        ObjectSetInteger(0, "ProfitB", OBJPROP_FONTSIZE, 10);
    }
    else
    {
        ObjectSetString(0, "ProfitB", OBJPROP_TEXT, "");
        ObjectSetInteger(0, "ProfitB", OBJPROP_COLOR, clrGray);
    }

    if(空单手数 > 0.0)
    {
        if(空单盈亏 > 0.0)
        {
            颜色2 = clrRed;
        }
        else
        {
            颜色2 = clrLime;
        }
        ObjectSetString(0, "ProfitS", OBJPROP_TEXT, "Sell " + IntegerToString(空单单数) + "单 , " + DoubleToString(空单手数, 2) + "手,  盈亏= " + DoubleToString(空单盈亏, 2));
        ObjectSetInteger(0, "ProfitS", OBJPROP_COLOR, 颜色2);
        ObjectSetInteger(0, "ProfitS", OBJPROP_FONTSIZE, 10);
    }
    else
    {
        ObjectSetString(0, "ProfitS", OBJPROP_TEXT, "");
        ObjectSetInteger(0, "ProfitS", OBJPROP_COLOR, clrGray);
    }
    
    if(空单手数 + 多单手数 > 0.0)
    {
        if(总盈亏 > 0.0)
        {
            颜色3 = clrRed;
        }
        else
        {
            颜色3 = clrLime;
        }
        ObjectSetString(0, "Profit", OBJPROP_TEXT, "总盈亏= " + DoubleToString(总盈亏, 2));
        ObjectSetInteger(0, "Profit", OBJPROP_COLOR, 颜色3);
        ObjectSetInteger(0, "Profit", OBJPROP_FONTSIZE, 12);
    }
    else
    {
        ObjectSetString(0, "Profit", OBJPROP_TEXT, "");
        ObjectSetInteger(0, "Profit", OBJPROP_COLOR, clrWhite);
    }

    double ask = SymbolInfoDouble(_Symbol,SYMBOL_ASK);
    double bid = SymbolInfoDouble(_Symbol,SYMBOL_BID);
    double_点差 = (ask - bid) / _Point;
    str_点差 = _Symbol + ": " + DoubleToString(double_点差, 1) + " PiPs";
    ObjectSetString(0, "Spread", OBJPROP_TEXT, str_点差);
    ObjectSetInteger(0, "Spread", OBJPROP_COLOR, clrWhite);
    ObjectSetInteger(0, "Spread", OBJPROP_FONTSIZE, 10);

    double margin = AccountInfoDouble(ACCOUNT_MARGIN);
    if(margin>0)
        Magin_Level = AccountInfoDouble(ACCOUNT_EQUITY)/margin*100;
    str_Ratio = "预付款比例: " + DoubleToString(Magin_Level,2);
    ObjectSetString(0, "预付款比例", OBJPROP_TEXT, str_Ratio);
    ObjectSetInteger(0, "预付款比例", OBJPROP_COLOR, clrWhite);
    ObjectSetInteger(0, "预付款比例", OBJPROP_FONTSIZE, 10);

    str_多单手数 = "多单手数: " + DoubleToString(多单累积,2);
    ObjectSetString(0, "多单手数", OBJPROP_TEXT, str_多单手数);
    ObjectSetInteger(0, "多单手数", OBJPROP_COLOR, clrWhite);
    ObjectSetInteger(0, "多单手数", OBJPROP_FONTSIZE, 10);

    str_空单手数 = "空单手数: " + DoubleToString(空单累积,2);
    ObjectSetString(0, "空单手数", OBJPROP_TEXT, str_空单手数);
    ObjectSetInteger(0, "空单手数", OBJPROP_COLOR, clrWhite);
    ObjectSetInteger(0, "空单手数", OBJPROP_FONTSIZE, 10);

    if(总盈亏<最大浮亏)
        最大浮亏 = 总盈亏;
    str_最大浮亏 = "最大浮亏: " + DoubleToString(最大浮亏,2);
    ObjectSetString(0, "最大浮亏", OBJPROP_TEXT, str_最大浮亏);
    ObjectSetInteger(0, "最大浮亏", OBJPROP_COLOR, clrWhite);
    ObjectSetInteger(0, "最大浮亏", OBJPROP_FONTSIZE, 10);

    double equity = AccountInfoDouble(ACCOUNT_EQUITY);
    if(equity<最小净值)
        最小净值 = equity;
    str_最小净值 = "最小净值: " + DoubleToString(最小净值,2);
    ObjectSetString(0, "最小净值", OBJPROP_TEXT, str_最小净值);
    ObjectSetInteger(0, "最小净值", OBJPROP_COLOR, clrWhite);
    ObjectSetInteger(0, "最小净值", OBJPROP_FONTSIZE, 10);
}

void Creat_Label_Balance()
{
    ObjectCreate(0, "Balance", OBJ_LABEL, 0, 0, 0);
    ObjectSetInteger(0, "Balance", OBJPROP_CORNER, CORNER_RIGHT_UPPER);
    ObjectSetInteger(0, "Balance", OBJPROP_XDISTANCE, 5);
    ObjectSetInteger(0, "Balance", OBJPROP_YDISTANCE, (int)label_YDISTANCE);
}

void Creat_Label_Equity()
{
    ObjectCreate(0, "Equity", OBJ_LABEL, 0, 0, 0);
    ObjectSetInteger(0, "Equity", OBJPROP_CORNER, CORNER_RIGHT_UPPER);
    ObjectSetInteger(0, "Equity", OBJPROP_XDISTANCE, 5);
    ObjectSetInteger(0, "Equity", OBJPROP_YDISTANCE, (int)label_YDISTANCE);
}

void Creat_Label_FreeMargin()
{
    ObjectCreate(0, "FreeMargin", OBJ_LABEL, 0, 0, 0);
    ObjectSetInteger(0, "FreeMargin", OBJPROP_CORNER, CORNER_RIGHT_UPPER);
    ObjectSetInteger(0, "FreeMargin", OBJPROP_XDISTANCE, 5);
    ObjectSetInteger(0, "FreeMargin", OBJPROP_YDISTANCE, (int)label_YDISTANCE);
}

void Creat_Label_ProfitB()
{
    ObjectCreate(0, "ProfitB", OBJ_LABEL, 0, 0, 0);
    ObjectSetInteger(0, "ProfitB", OBJPROP_CORNER, CORNER_RIGHT_UPPER);
    ObjectSetInteger(0, "ProfitB", OBJPROP_XDISTANCE, 5);
    ObjectSetInteger(0, "ProfitB", OBJPROP_YDISTANCE, (int)label_YDISTANCE);
}

void Creat_Label_ProfitS()
{
    ObjectCreate(0, "ProfitS", OBJ_LABEL, 0, 0, 0);
    ObjectSetInteger(0, "ProfitS", OBJPROP_CORNER, CORNER_RIGHT_UPPER);
    ObjectSetInteger(0, "ProfitS", OBJPROP_XDISTANCE, 5);
    ObjectSetInteger(0, "ProfitS", OBJPROP_YDISTANCE, (int)label_YDISTANCE);
}

void Creat_Label_Profit()
{
    ObjectCreate(0, "Profit", OBJ_LABEL, 0, 0, 0);
    ObjectSetInteger(0, "Profit", OBJPROP_CORNER, CORNER_RIGHT_UPPER);
    ObjectSetInteger(0, "Profit", OBJPROP_XDISTANCE, 5);
    ObjectSetInteger(0, "Profit", OBJPROP_YDISTANCE, (int)label_YDISTANCE);
}

void Creat_Label_Spread()
{
    ObjectCreate(0, "Spread", OBJ_LABEL, 0, 0, 0);
    ObjectSetInteger(0, "Spread", OBJPROP_CORNER, CORNER_RIGHT_UPPER);
    ObjectSetInteger(0, "Spread", OBJPROP_YDISTANCE, 140);
    ObjectSetInteger(0, "Spread", OBJPROP_XDISTANCE, 10);
}

void Creat_Label_MarginLevel()
{
    ObjectCreate(0, "预付款比例", OBJ_LABEL, 0, 0, 0);
    ObjectSetInteger(0, "预付款比例", OBJPROP_CORNER, CORNER_RIGHT_UPPER);
    ObjectSetInteger(0, "预付款比例", OBJPROP_YDISTANCE, 160);
    ObjectSetInteger(0, "预付款比例", OBJPROP_XDISTANCE, 10);
}

void Creat_Label_BuyOrderLots()
{
    ObjectCreate(0, "多单手数", OBJ_LABEL, 0, 0, 0);
    ObjectSetInteger(0, "多单手数", OBJPROP_CORNER, CORNER_RIGHT_UPPER);
    ObjectSetInteger(0, "多单手数", OBJPROP_YDISTANCE, 180);
    ObjectSetInteger(0, "多单手数", OBJPROP_XDISTANCE, 10);
}

void Creat_Label_SellOrderLots()
{
    ObjectCreate(0, "空单手数", OBJ_LABEL, 0, 0, 0);
    ObjectSetInteger(0, "空单手数", OBJPROP_CORNER, CORNER_RIGHT_UPPER);
    ObjectSetInteger(0, "空单手数", OBJPROP_YDISTANCE, 200);
    ObjectSetInteger(0, "空单手数", OBJPROP_XDISTANCE, 10);
}

void Creat_Label_PendingLoss()
{
    ObjectCreate(0, "最大浮亏", OBJ_LABEL, 0, 0, 0);
    ObjectSetInteger(0, "最大浮亏", OBJPROP_CORNER, CORNER_RIGHT_UPPER);
    ObjectSetInteger(0, "最大浮亏", OBJPROP_YDISTANCE, 220);
    ObjectSetInteger(0, "最大浮亏", OBJPROP_XDISTANCE, 10);
}

void Creat_Label_LowestEquity()
{
    ObjectCreate(0, "最小净值", OBJ_LABEL, 0, 0, 0);
    ObjectSetInteger(0, "最小净值", OBJPROP_CORNER, CORNER_RIGHT_UPPER);
    ObjectSetInteger(0, "最小净值", OBJPROP_YDISTANCE, 240);
    ObjectSetInteger(0, "最小净值", OBJPROP_XDISTANCE, 10);
}

void ButtonCreate(string Name, string txt1, string txt2, int XX, int YX, int XL, int YL, int WZ, color clr, color back_clr, color border_clr, bool ZHClr)
{
    if(ObjectFind(0, Name)==-1)
    {
        ObjectCreate(0, Name, OBJ_BUTTON, 0, 0, 0);
        ObjectSetInteger(0, Name, OBJPROP_XDISTANCE, XX);
        ObjectSetInteger(0, Name, OBJPROP_YDISTANCE, YX);
        ObjectSetInteger(0, Name, OBJPROP_XSIZE, XL);
        ObjectSetInteger(0, Name, OBJPROP_YSIZE, YL);
        ObjectSetInteger(0, Name, OBJPROP_CORNER, (ENUM_BASE_CORNER)WZ);
        ObjectSetString(0, Name, OBJPROP_FONT, "微软雅黑");
        ObjectSetInteger(0, Name, OBJPROP_FONTSIZE, 13);
        ObjectSetInteger(0, Name, OBJPROP_BORDER_COLOR, border_clr);
    }
    if(ObjectGetInteger(0, Name, OBJPROP_STATE)==1)
    {
        if(ZHClr)
        {
            ObjectSetInteger(0, Name, OBJPROP_COLOR, back_clr);
            ObjectSetInteger(0, Name, OBJPROP_BGCOLOR, clr);
        }
        ObjectSetString(0, Name, OBJPROP_TEXT, txt2);
    }
    else
    {
        ObjectSetInteger(0, Name, OBJPROP_COLOR, clr);
        ObjectSetInteger(0, Name, OBJPROP_BGCOLOR, back_clr);
        ObjectSetString(0, Name, OBJPROP_TEXT, txt1);
    }
}

void OnTimer() 
{
    if(ObjectFind(0, "Button0")==-1)
    {
        ObjectCreate(0, "Button0", OBJ_BUTTON, 0, 0, 0);
        ObjectSetInteger(0, "Button0", OBJPROP_XDISTANCE, 105);
        ObjectSetInteger(0, "Button0", OBJPROP_YDISTANCE, 30);
        ObjectSetInteger(0, "Button0", OBJPROP_XSIZE, 95);
        ObjectSetInteger(0, "Button0", OBJPROP_YSIZE, 25);
        ObjectSetInteger(0, "Button0", OBJPROP_CORNER, CORNER_RIGHT_LOWER);
        ObjectSetString(0, "Button0", OBJPROP_FONT, "微软雅黑");
        ObjectSetInteger(0, "Button0", OBJPROP_FONTSIZE, 13);
        ObjectSetInteger(0, "Button0", OBJPROP_COLOR, clrWhite);
        ObjectSetInteger(0, "Button0", OBJPROP_BGCOLOR, clrRoyalBlue);
        ObjectSetInteger(0, "Button0", OBJPROP_BORDER_COLOR, clrDodgerBlue);
        ObjectSetString(0, "Button0", OBJPROP_TEXT, "全部平仓");
    }
    
    if(ObjectGetInteger(0, "Button0", OBJPROP_STATE)==1)
    {
        CloseAllOrders();
        Sleep(1000);
        ObjectSetInteger(0, "Button0", OBJPROP_STATE, 0);
    }
}
