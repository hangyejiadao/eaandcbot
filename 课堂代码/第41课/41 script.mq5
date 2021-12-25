#property copyright "Copyright 2017, MetaQuotes Software Corp."
#property link      "https://www.mql5.com"
#property version   "1.00"
void OnStart()
  {
    //historyorders();
    string symbol="GBPUSD";
    int type=1;
    int magic=0; 
    double op;
    datetime optime;
    double lots;
    getlasthistory(symbol,type,magic,op,optime,lots);
    
    int c=0;
  }
void historydeals()
  {
     HistorySelect(0,TimeCurrent());
     int dealstotal=HistoryDealsTotal();
     for(int i=0;i<dealstotal;i++)
      {
        int dealticket=HistoryDealGetTicket(i);
        if(dealticket>0)
         {
           datetime optime=HistoryDealGetInteger(dealticket,DEAL_TIME);
           int orderid=HistoryDealGetInteger(dealticket,DEAL_ORDER);
           string symbol=HistoryDealGetString(dealticket,DEAL_SYMBOL);
           int type=HistoryDealGetInteger(dealticket,DEAL_TYPE);
           int direction=HistoryDealGetInteger(dealticket,DEAL_ENTRY);
           double volume=HistoryDealGetDouble(dealticket,DEAL_VOLUME);
           double price=HistoryDealGetDouble(dealticket,DEAL_PRICE);
           
           int b=9;
         }
      }
  }
void historyorders()
  {
     HistorySelect(0,TimeCurrent());
     int Orderstotal=HistoryOrdersTotal();
     for(int i=0;i<Orderstotal;i++)
      {
        int Orderticket=HistoryOrderGetTicket(i);
        if(Orderticket>0)
         {
           datetime optime=HistoryOrderGetInteger(Orderticket,ORDER_TIME_SETUP);
           string symbol=HistoryOrderGetString(Orderticket,ORDER_SYMBOL);
           int type=HistoryOrderGetInteger(Orderticket,ORDER_TYPE);
           double volume=HistoryOrderGetDouble(Orderticket,ORDER_VOLUME_INITIAL);
           double price=HistoryOrderGetDouble(Orderticket,ORDER_PRICE_OPEN);
           double sl=HistoryOrderGetDouble(Orderticket,ORDER_SL);
           double tp=HistoryOrderGetDouble(Orderticket,ORDER_TP);
           int b=9;
         }
      }
  }
void getlasthistory(string symbol,int type,int magic,double &op,datetime &optime,double &lots)
  {
     HistorySelect(0,TimeCurrent());
     int dealstotal=HistoryDealsTotal();
     for(int i=dealstotal-1;i>=0;i--)
      {
        int dealticket=HistoryDealGetTicket(i);
        if(dealticket>0)
         {
           if(HistoryDealGetInteger(dealticket,DEAL_ENTRY)==DEAL_ENTRY_OUT && HistoryDealGetString(dealticket,DEAL_SYMBOL)==symbol && HistoryDealGetInteger(dealticket,DEAL_TYPE)==type)
            {
               if(magic==0)
                {
                  optime=HistoryDealGetInteger(dealticket,DEAL_TIME);
                  lots=HistoryDealGetDouble(dealticket,DEAL_VOLUME);
                  op=HistoryDealGetDouble(dealticket,DEAL_PRICE);
                  break;
                }
               else
                {
                  if(HistoryDealGetInteger(dealticket,DEAL_MAGIC)==magic)
                   {
                     optime=HistoryDealGetInteger(dealticket,DEAL_TIME);
                     lots=HistoryDealGetDouble(dealticket,DEAL_VOLUME);
                     op=HistoryDealGetDouble(dealticket,DEAL_PRICE);
                     break;
                   }
                }
            }
         }
      }
  }