 
#include <vector>
using namespace std;
#ifdef _DEBUG
#define new DEBUG_NEW
#endif
#pragma pack(push,1)
struct MqlRates
{
	__int64     time;         // 周期开始时间
	double   open;         // 开盘价
	double   high;         // 周期最高价
	double   low;          // 周期最低价
	double   close;        // 收盘价
	unsigned __int64     tick_volume;  // 订单交易量
	int      spread;       // 点差
	unsigned __int64     real_volume;  // 交易量
};
#pragma pack(pop)
 
extern "C" double PASCAL EXPORT add(double a,int b)
{
 

   return(a+b);
}
extern "C" WCHAR* PASCAL EXPORT stest(WCHAR*  a)
{
	AFX_MANAGE_STATE(AfxGetStaticModuleState());

	return(a);
}
extern "C" double PASCAL EXPORT arr(double *a,int asize, int *b,int bsize, WCHAR* *c, int csize)
{
 
	vector<double> va(a, a + asize);
	reverse(va.begin(), va.end());
	double jishu = 0;
	for (int i=0;i<asize;i++)
	{
		jishu = jishu + a[i];
	}
	for (int i1=0;i1<bsize;i1++)
	{
		jishu = jishu + b[i1];
	}
	for (int i2=0;i2<csize;i2++)
	{
        
	}
	return(va[0]);
}
extern "C" BOOL   EXPORT buyok(MqlRates *h4rate, double *h4bandslow, double *m30maxiao, double *m30mada, double *m30k, double *m30d, int sizeall)
{
	 
	vector<MqlRates> vh4rate(h4rate, h4rate + sizeall);
	reverse(vh4rate.begin(), vh4rate.end());

	vector<double> vh4bandslow(h4bandslow, h4bandslow + sizeall);
	reverse(vh4bandslow.begin(), vh4bandslow.end());

	vector<double> vm30maxiao(m30maxiao, m30maxiao + sizeall);
	reverse(vm30maxiao.begin(), vm30maxiao.end());

	vector<double> vm30mada(m30mada, m30mada + sizeall);
	reverse(vm30mada.begin(), vm30mada.end());

	vector<double> vm30k(m30k, m30k + sizeall);
	reverse(vm30k.begin(), vm30k.end());

	vector<double> vm30d(m30d, m30d + sizeall);
	reverse(vm30d.begin(), vm30d.end());
	BOOL a = FALSE;
	if (vh4rate[0].low<vh4bandslow[0] && vm30maxiao[0]>vm30mada[0] && vm30k[0] > vm30d[0] && vm30k[1] < vm30d[1])
	{
		a = TRUE;
	}
	else
	{
		a = FALSE;
	}
	return(a);
}