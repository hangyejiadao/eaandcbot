namespace PinbarOnnxBot.Core.Infrastructure
{
    /// <summary>定义受控模型目录中的只读资源加载边界。</summary>
    public interface IModelResourceLoader
    {
        /// <summary>读取允许清单中的模型资源，不允许网络或目录扫描。</summary>
        /// <param name="fileName">不包含目录穿越片段的允许文件名。</param>
        /// <returns>经过完整性验证的资源字节。</returns>
        byte[] Load(string fileName);
    }
}
