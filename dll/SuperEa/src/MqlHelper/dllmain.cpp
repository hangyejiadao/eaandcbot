// dllmain.cpp : 定义 DLL 应用程序的入口点。
#include "pch.h"
#include<math.h>
#include"dllmain.h"
#include"Order.h"
#include <string>
 
#include<vector>
class Position
{
public:
	Position();
	~Position();

private:

};

Position::Position()
{
}

Position::~Position()
{
}
using namespace std;
BOOL APIENTRY DllMain(HMODULE hModule,
	DWORD  ul_reason_for_call,
	LPVOID lpReserved
)
{
	switch (ul_reason_for_call)
	{
	case DLL_PROCESS_ATTACH:
	case DLL_THREAD_ATTACH:
	case DLL_THREAD_DETACH:
	case DLL_PROCESS_DETACH:
		break;
	}
	return TRUE;
}
 
_declspec(dllexport)double add(double a, double b) {
	return a + b;
}

_declspec(dllexport)double divided(double a, double b) {
	if (b != 0)
	{
		return a / b;
	}
	return 0;
}

_declspec(dllexport)double getLot(int percent, double account) {
	float lot;
	if (account < 200) {
		lot = 0.01;
	}
	else
	{
		lot = account * percent / 100 / 1000;
	}
	return lot; 
}


_declspec(dllexport) int Test(Order& m) { 
	return  123123123;
}

_declspec(dllexport)void clear() {
 
}

 
_declspec(dllexport)void Handle(string key,int reduceLot) { 
 
}
