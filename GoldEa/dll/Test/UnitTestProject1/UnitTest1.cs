using System;

using Helpers;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UnitTestProject1 {
    [TestClass]
    public class UnitTest1 {
        [TestMethod]
        public void TestMethod1() {
            HttpHelper.Post("https://oapi.dingtalk.com/robot/send?access_token=c849b2d550456c23ae3517d978157d4fb5c678c994012f3e855db9eb9a08dc8f", @"{
    ""msgtype"": ""text"",
    ""text"": {
        ""content"": ""我就是我, 是不一样的烟火双向对冲""
    }
}");
        }
    }
}
