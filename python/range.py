from datetime import datetime
import MetaTrader5 as mt5 
# 显示有关MetaTrader 5程序包的数据 
print("MetaTrader5 package author: ",mt5.__author__) 
print("MetaTrader5 package version: ",mt5.__version__) 
  
# import the 'pandas' module for displaying data obtained in the tabular form
import pandas as pd
pd.set_option('display.max_columns', 500) # number of columns to be displayed
pd.set_option('display.width', 1500)      # max table width to display
# import pytz module for working with time zone
import pytz 
 
# 建立与MetaTrader 5程序端的连接 
if not mt5.initialize():
    print("initialize() failed, error code =",mt5.last_error()) 
    quit()
 
# set time zone to UTC
timezone = pytz.timezone("Etc/UTC")
# create 'datetime' objects in UTC time zone to avoid the implementation of a local time zone offset
utc_from = datetime(2021, 1, 10, tzinfo=timezone)
utc_to = datetime(2024, 11, 11, hour = 13, tzinfo=timezone)
# get bars from USDJPY M5 within the interval of 2020.01.10 00:00 - 2020.01.11 13:00 in UTC time zone
btcUsdrates = mt5.copy_rates_range("BTCUSD", mt5.TIMEFRAME_H1, utc_from, utc_to)
btcJpyrates = mt5.copy_rates_range("BTCJPY", mt5.TIMEFRAME_H1, utc_from, utc_to)
usdjprate=mt5.copy_rates_range("USDJPY",mt5.TIMEFRAME_H1,utc_from,utc_to)
eurusdrate=mt5.copy_rates_range("EURUSD",mt5.TIMEFRAME_M1,utc_from,utc_to)

# shut down connection to the MetaTrader 5 terminal
mt5.shutdown() 
 
# display each element of obtained data in a new line

# create DataFrame out of the obtained data
btcUsdrates_frame = pd.DataFrame(btcUsdrates)
btcJpyrates_frame = pd.DataFrame(btcJpyrates)

usdjpy_frame=pd.DataFrame(usdjprate)
print(btcJpyrates_frame.head(10))
# convert time in seconds into the 'datetime' format
btcUsdrates_frame['time']=pd.to_datetime(btcUsdrates_frame['time'], unit='s') 
btcJpyrates_frame['time']=pd.to_datetime(btcJpyrates_frame['time'], unit='s') 
usdjpy_frame['time']=pd.to_datetime(usdjprate['time'],unit='s')

btcusddic= btcUsdrates_frame.set_index('time').to_dict()

btcjpyddic=btcJpyrates_frame.set_index('time').to_dict()
usdjpyddic=usdjpy_frame.set_index('time').to_dict()
print(btcusddic.keys())

# for ui  in list(btcusddic【】):
#    print(ui)
import time
dic={}

# for t in ( btcusddic['open'].keys()):
#      if(t in  btcjpyddic['close'].keys()):
#         if(t in  btcusddic['close'].keys()):
#             diff=(btcjpyddic['close'][t] -btcusddic['close'][t])
#             dic[t]=diff

for t in ( btcusddic['open'].keys()):
     if(t in  btcjpyddic['close'].keys()):
        if(t in  btcusddic['close'].keys()):
            if(t in usdjpyddic['close'].keys()): 
                    diff=(btcjpyddic['close'][t] -btcusddic['close'][t]*usdjpyddic['close'][t])
                    dic[t]=diff
for t in dic.keys():
    print(t.strftime("%Y-%m-%d %H:%M:%S")+"   :  "+ str(dic[t]))

# display data
print("\nDisplay dataframe with data")
print(btcUsdrates_frame.head(10))
print(btcJpyrates_frame.head(10))


import numpy as np

import matplotlib.pyplot as plt

from matplotlib import pyplot as plt
import numpy as np

xpoints=np.array([0,10])
ypoints=np.array([0,100])
plt.plot(dic.keys(),dic.values())
plt.show()
 