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
double roundA(double number, int bits) {
	stringstream ss;
	ss << fixed << showpoint << setprecision(bits) << number;
	ss >> number;
	return number;
}
TEST(TestCaseName, TestName) {
	double A = 0.01;
	double B = 0.02;
	double res = A + B;
	double dddddd = 3.0 / 100.0;
	float resAA = 0.03 - dddddd;
double ccc=	roundA(dddddd, 2);
	double i = 0;

}


