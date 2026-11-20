using PinbarOnnxBot.Onnx;
using Xunit;

namespace PinbarOnnxBot.Tests.Infrastructure
{
    /// <summary>验证与 cBot 共用的 ONNX Runtime 最小推理路径。</summary>
    public sealed class OnnxCompatibilityProbeTests
    {
        /// <summary>确认 x64 CPU 会话能够读取 float32 张量并得到冻结输出。</summary>
        [Fact]
        public void Run_ReturnsExpectedFloat32Score()
        {
            var score = OnnxCompatibilityProbe.Run();

            Assert.Equal(3.6f, score, 5);
        }
    }
}
