using System;
using System.Collections.Generic;

namespace TestTable
{
    internal class TestModel
    {
        public string ID { get; internal set; }
        public int Age { get; internal set; }
        public DateTime Birthday { get; internal set; }
        public int Sex { get; internal set; }
        public string Name { get; internal set; }
        public List<TestModel> Childrens { get; internal set; }
    }
}