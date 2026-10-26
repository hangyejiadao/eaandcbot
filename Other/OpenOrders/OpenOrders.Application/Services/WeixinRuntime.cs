using System.Collections.Concurrent;

namespace OpenOrders.Application.Services;

/// <summary>只在服务端内存中保存一个用户的短期二维码和配对状态。</summary>
/// <param name="ProviderId">绑定成功后使用的本人模型编号。</param>
/// <param name="SkillId">绑定成功后使用的本人可选 Skill 编号。</param>
/// <param name="QrCode">不向浏览器直接暴露的远程扫码标识。</param>
/// <param name="Image">在服务端生成的 PNG 数据地址。</param>
/// <param name="Enabled">绑定确认后是否立即开始接收微信消息。</param>
/// <param name="Model">微信回复使用的项目内模型名称。</param>
public sealed record WeixinPendingLogin(int ProviderId, int? SkillId, string QrCode, string Image,
    bool Enabled = true, string? Model = null)
{
    /// <summary>浏览器可使用的随机本地会话编号，仍需校验网站用户。</summary>
    public Guid Id { get; } = Guid.NewGuid();

    /// <summary>本地五分钟有效期，不能延长远程二维码有效期。</summary>
    public DateTime ExpiresUtc { get; } = DateTime.UtcNow.AddMinutes(5);

    /// <summary>当前经过白名单验证的扫码轮询地址。</summary>
    public string BaseUrl { get; set; } = WeixinProtocolClient.DefaultBaseUrl;

    /// <summary>远程扫码状态，不保存原始响应或 token。</summary>
    public string Status { get; set; } = "wait";

    /// <summary>防止同一二维码同时提交多个状态轮询或重复配对码。</summary>
    public SemaphoreSlim PollGate { get; } = new(1, 1);
}

/// <summary>协调扫码会话、用户配置变更和后台接收任务的即时取消。</summary>
public sealed class WeixinRuntime
{
    /// <summary>按网站用户隔离的短期扫码会话；不落盘保存二维码。</summary>
    public ConcurrentDictionary<string, WeixinPendingLogin> Logins { get; } = new(StringComparer.Ordinal);

    /// <summary>账号修改期间的用户锁，不跨用户阻塞。</summary>
    private readonly ConcurrentDictionary<string, SemaphoreSlim> gates = new(StringComparer.Ordinal);

    /// <summary>由后台任务持有并负责释放的取消源。</summary>
    private readonly ConcurrentDictionary<string, CancellationTokenSource> receivers = new(StringComparer.Ordinal);

    /// <summary>取得当前用户绑定和配置变更使用的独立锁。</summary>
    /// <param name="owner">已认证网站用户。</param>
    /// <returns>调用方需要成对等待及释放的锁。</returns>
    public SemaphoreSlim GetGate(string owner)
    {
        return gates.GetOrAdd(owner, _ => new SemaphoreSlim(1, 1));
    }

    /// <summary>注册当前账号接收任务，替换前先取消旧任务。</summary>
    /// <param name="owner">账号所属网站用户。</param>
    /// <param name="source">由后台任务负责释放的取消源。</param>
    public void RegisterReceiver(string owner, CancellationTokenSource source)
    {
        CancelReceiver(owner);
        receivers[owner] = source;
    }

    /// <summary>暂停、换配置或解除绑定时立即取消网络和 AI 请求。</summary>
    /// <param name="owner">需要停止接收的网站用户。</param>
    public void CancelReceiver(string owner)
    {
        if (receivers.TryRemove(owner, out var source))
        {
            try
            {
                source.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // 后台任务可能已经完成并释放取消源。
            }
        }
    }

    /// <summary>后台任务结束时只移除自身登记，不影响后续新任务。</summary>
    /// <param name="owner">任务所属网站用户。</param>
    /// <param name="source">即将释放的原取消源。</param>
    public void RemoveReceiver(string owner, CancellationTokenSource source)
    {
        receivers.TryRemove(new KeyValuePair<string, CancellationTokenSource>(owner, source));
    }
}
