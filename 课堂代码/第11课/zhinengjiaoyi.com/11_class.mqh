#include <zhinengjiaoyi.com\10_class.mqh>
class B:public A
{
  public:
  B():A()
  {
    A::p=12;
    printf(__FUNCTION__);
  }
  ~B()
  {
    printf(__FUNCTION__);
  }
  int add(int x,int y,int z,int w)
   {
     return(x+y+z+w);
   }
  int add(int x,int y)
   {
     return(x+y);
   }
  void xiexie()
   {
     printf(__FUNCTION__);
   }
};