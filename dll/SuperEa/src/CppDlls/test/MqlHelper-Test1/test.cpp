#include "pch.h"
#include <iomanip>
#include <math.h>
#include<cmath>
#include<iostream>
using namespace std;
double getLot(int percent, double account) {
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
double roundA(float number,   int bits) {
	stringstream ss;
	ss << fixed << setprecision(bits) << number;
	ss >> number;
	return number;
}
TEST(TestCaseName, TestName) {
	double res = getLot(10, 8891);
	double a = roundA(res, 2); 

}


