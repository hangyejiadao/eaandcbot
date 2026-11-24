using System.Reflection;
using OpenOrders.Application.Services;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>
/// 黄金看板的数学件测试：看板核心是私有静态数学方法（Spearman 秩相关、岭回归、滚动 z），
/// 经反射调用验证其数值正确性——尤其是 SHAP 恒等式（截距 + Σ权重×训练均值 = 目标均值），
/// 这是瀑布图「贡献精确相加等于预测值」的根。
/// </summary>
public sealed class GoldDashboardTests
{
    /// <summary>按名取得 GoldDashboard 的私有静态方法。</summary>
    /// <param name="name">方法名。</param>
    /// <returns>方法信息。</returns>
    private static MethodInfo GetMethod(string name)
    {
        return typeof(GoldDashboard).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new InvalidOperationException("缺少方法 " + name);
    }

    /// <summary>Spearman 秩相关：完全同序应为 1，完全逆序应为 -1。</summary>
    [Fact]
    public void Spearman_Monotonic_ReturnsPlusMinusOne()
    {
        MethodInfo spearman = GetMethod("Spearman");
        double[] mono = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
        var same = (double?)spearman.Invoke(null, [mono, mono.Select(value => value * 2).ToArray()]);
        var reversed = (double?)spearman.Invoke(null, [mono, mono.Select(value => 22 - value * 2).ToArray()]);
        Assert.NotNull(same);
        Assert.NotNull(reversed);
        Assert.Equal(1, same!.Value, 9);
        Assert.Equal(-1, reversed!.Value, 9);
    }

    /// <summary>Spearman 秩相关：并列值取平均秩，手算期望 0.99826。</summary>
    [Fact]
    public void Spearman_Ties_UsesAverageRanks()
    {
        MethodInfo spearman = GetMethod("Spearman");
        var result = (double?)spearman.Invoke(null, [
            new double[] { 1, 2, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 },
            new double[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }]);
        Assert.NotNull(result);
        Assert.Equal(0.99826, result!.Value, 3);
    }

    /// <summary>岭回归：无噪线性数据应近似还原真实权重，且截距恒等式精确成立。</summary>
    [Fact]
    public void FitRidge_RecoversWeights_AndShapIdentityHolds()
    {
        MethodInfo fit = GetMethod("FitRidge");
        var random = new Random(42);
        var xs = new double[200][];
        var ys = new double[200];
        for (int i = 0; i < 200; i++)
        {
            double x1 = random.NextDouble() * 4 - 2;
            double x2 = random.NextDouble() * 4 - 2;
            xs[i] = [x1, x2];
            ys[i] = 3 + 2 * x1 - x2;
        }

        object result = fit.Invoke(null, [xs, ys])!;
        FieldInfo[] fields = result.GetType().GetFields();
        var weights = (double[])fields[0].GetValue(result)!;
        double intercept = (double)fields[1].GetValue(result)!;
        var means = (double[])fields[2].GetValue(result)!;
        double targetMean = (double)fields[3].GetValue(result)!;
        Assert.Equal(2, weights[0], 1);
        Assert.Equal(-1, weights[1], 1);
        double identity = intercept;
        for (int j = 0; j < weights.Length; j++)
        {
            identity += weights[j] * means[j];
        }

        Assert.Equal(targetMean, identity, 9);
    }

    /// <summary>滚动 z：常数序列应为 0，末尾尖峰应给出明显正 z。</summary>
    [Fact]
    public void RollingZ_FlatIsZero_SpikeIsPositive()
    {
        MethodInfo rollingZ = GetMethod("RollingZ");
        var flat = new double?[300];
        var spike = new double?[300];
        for (int i = 0; i < 300; i++)
        {
            flat[i] = 5.0;
            spike[i] = 100 + (i % 7);
        }

        spike[^1] = 130;
        var zFlat = (double?[])rollingZ.Invoke(null, [flat, 252, 120])!;
        var zSpike = (double?[])rollingZ.Invoke(null, [spike, 252, 120])!;
        Assert.Equal(0, zFlat[^1]);
        Assert.NotNull(zSpike[^1]);
        Assert.True(zSpike[^1]!.Value > 3);
    }
}
