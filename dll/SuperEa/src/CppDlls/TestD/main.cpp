#include <iomanip> 
#include <iostream> 
#include <iomanip>
#include <math.h>
#include<cmath>
#include<iostream> 
#include<math.h>
#include <sstream>std::stringstream ss;
using namespace std;
double roundA(double number, int bits) {
	stringstream ss;
	ss << fixed << showpoint << setprecision(bits) << number;
	ss >> number;
	return number;
}
template <class Type>
Type stringToNum(const string& str)
{
	istringstream iss(str);
	Type num;
	iss >> num;
	return num;
}

int main()
{
	double x = 3 / 100; // not what you want 
	double y = 13.0 / 3;
	double z = (double)3 / (double)100;
	double   fractpart, intpart;

 
	fractpart = modf(z, &intpart);
	//stringstream ss;
	//ss << fixed << showpoint;
	//ss << setprecision(2);

	//ss << z << endl; // prints 4.33 
	//ss >> z;
	//double dddd = roundA(z, 2);
	//float a = stringToNum<float>("0.03");

	double n2 = 3.0;
	double n3 = 100.0;


	string   num_str(std::to_string(n2 / n3));

	float ddd = stringToNum<float>(num_str);
	double num_double1 = std::stod(num_str);
	float num_double2 = std::stod(num_str);
	return 0;
}

