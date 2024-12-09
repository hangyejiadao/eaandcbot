// dllmain.cpp : 定义 DLL 应用程序的入口点。
#include "pch.h"
#include<curl/curl.h>
#include<string.h>
#include <string>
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

#define  EXPFUNC __declspec(dllexport)
size_t WriteCallback(void* contents, size_t size, size_t nmemb, std::string* output) {
	size_t totalSize = size * nmemb;
	output->append(static_cast<char*>(contents), totalSize);
	return totalSize;
}

wchar_t* multi_Byte_To_Wide_Char(string& pKey)
{
	//string 转 char*
	const	char* pCStrKey = pKey.c_str();
	//第一次调用返回转换后的字符串长度，用于确认为wchar_t*开辟多大的内存空间
	int pSize = MultiByteToWideChar(CP_OEMCP, 0, pCStrKey, strlen(pCStrKey) + 1, NULL, 0);
	wchar_t* pWCStrKey = new wchar_t[pSize];
	//第二次调用将单字节字符串转换成双字节字符串
	MultiByteToWideChar(CP_OEMCP, 0, pCStrKey, strlen(pCStrKey) + 1, pWCStrKey, pSize);
	return pWCStrKey;
}
EXPFUNC wchar_t* __stdcall Post(wchar_t* url, wchar_t* content) {



	size_t len = wcslen(url) + 1;
	size_t converted = 0;
	char* CStr;
	CStr = (char*)malloc(len * sizeof(char));
	wcstombs_s(&converted, CStr, len, url, _TRUNCATE);



	size_t len1 = wcslen(content) + 1;
	size_t converted1 = 0;
	char* CStr1;
	CStr1 = (char*)malloc(len * sizeof(char));
	wcstombs_s(&converted1, CStr1, len1, content, _TRUNCATE);



	CURL* curl;
	CURLcode res;
	curl = curl_easy_init();
	std::string response_data;
	if (curl) {
		curl_easy_setopt(curl, CURLOPT_CUSTOMREQUEST, "POST");
		curl_easy_setopt(curl, CURLOPT_URL, CStr);
		curl_easy_setopt(curl, CURLOPT_FOLLOWLOCATION, 1L);
		curl_easy_setopt(curl, CURLOPT_DEFAULT_PROTOCOL, "https");
		struct curl_slist* headers = NULL;
		headers = curl_slist_append(headers, "Content-Type: application/json");
		curl_easy_setopt(curl, CURLOPT_HTTPHEADER, headers);
		const char* data = "{\r\n  \"msgtype\": \"text\",\r\n  \"text\": {\r\n    \"content\": \"Hi，123\"\r\n  }\r\n}";
		curl_easy_setopt(curl, CURLOPT_POSTFIELDS, CStr1);


		curl_easy_setopt(curl, CURLOPT_WRITEFUNCTION, WriteCallback);
		curl_easy_setopt(curl, CURLOPT_WRITEDATA, &response_data);
		res = curl_easy_perform(curl);
	}
	curl_easy_cleanup(curl);
	return multi_Byte_To_Wide_Char(response_data);

}


