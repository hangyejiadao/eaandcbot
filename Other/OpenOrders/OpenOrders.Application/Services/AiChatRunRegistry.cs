using System.Collections.Concurrent;

namespace OpenOrders.Application.Services;

/// <summary>登记正在执行的 AI 对话轮次，使已认证用户可以从任意通道取消自己正在生成的回复。</summary>
public sealed class AiChatRunRegistry
{
    /// <summary>以用户加运行标识或会话编号为键的在途轮次取消源；与定时任务的数据库取消互不相关。</summary>
    private readonly ConcurrentDictionary<string, CancellationTokenSource> runs = new(StringComparer.Ordinal);

    /// <summary>登记一轮新对话并返回与之绑定的取消源；传入运行标识时可按标识取消。</summary>
    /// <param name="owner">已经认证的用户名，登记与取消都按此隔离。</param>
    /// <param name="runId">可选的本轮运行标识，由发起方生成并用于取消。</param>
    /// <returns>本轮独享的取消源，轮次结束后由登记方负责注销并释放。</returns>
    public CancellationTokenSource BeginRun(string owner, string? runId)
    {
        var source = new CancellationTokenSource();
        if (!string.IsNullOrWhiteSpace(runId))
        {
            runs[RunKey(owner, runId)] = source;
        }
        return source;
    }

    /// <summary>在会话编号确定后，把同一取消源再登记到会话键下，允许只按会话取消本轮。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="conversationId">已持久化的会话编号；未确定时忽略。</param>
    /// <param name="source">BeginRun 返回的本轮取消源。</param>
    public void AttachConversation(string owner, int conversationId, CancellationTokenSource source)
    {
        if (conversationId > 0)
        {
            runs[ConversationKey(owner, conversationId)] = source;
        }
    }

    /// <summary>取消本人正在执行的轮次；优先按运行标识查找，其次按会话编号查找。</summary>
    /// <param name="owner">已经认证的用户名，只能取消本人登记的轮次。</param>
    /// <param name="conversationId">可选的会话编号；零表示不按会话查找。</param>
    /// <param name="runId">可选的运行标识；空表示不按标识查找。</param>
    /// <returns>找到并触发了某个在途轮次时返回 true；没有匹配轮次时返回 false 且不产生副作用。</returns>
    public bool Cancel(string owner, int conversationId, string? runId)
    {
        CancellationTokenSource? source = null;
        if (!string.IsNullOrWhiteSpace(runId)
            && runs.TryGetValue(RunKey(owner, runId), out var byRun))
        {
            source = byRun;
        }
        if (source == null
            && conversationId > 0
            && runs.TryGetValue(ConversationKey(owner, conversationId), out var byConversation))
        {
            source = byConversation;
        }
        if (source == null)
        {
            return false;
        }
        source.Cancel();
        return true;
    }

    /// <summary>注销一轮对话的全部登记；仅当登记仍指向同一取消源时才移除，避免误删同会话的后续轮次。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="conversationId">本轮会话编号；未确定时只注销运行标识键。</param>
    /// <param name="runId">BeginRun 时使用的运行标识；空时只注销会话键。</param>
    /// <param name="source">BeginRun 返回的本轮取消源。</param>
    public void EndRun(string owner, int conversationId, string? runId, CancellationTokenSource source)
    {
        if (!string.IsNullOrWhiteSpace(runId))
        {
            RemoveIfCurrent(RunKey(owner, runId), source);
        }
        if (conversationId > 0)
        {
            RemoveIfCurrent(ConversationKey(owner, conversationId), source);
        }
    }

    /// <summary>仅当字典中的值仍是指定取消源时才移除该键。</summary>
    /// <param name="key">登记键。</param>
    /// <param name="source">期望仍登记着的取消源。</param>
    private void RemoveIfCurrent(string key, CancellationTokenSource source)
    {
        var entry = new KeyValuePair<string, CancellationTokenSource>(key, source);
        ((ICollection<KeyValuePair<string, CancellationTokenSource>>)runs).Remove(entry);
    }

    /// <summary>生成按运行标识隔离的登记键。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="runId">运行标识。</param>
    /// <returns>字典登记键。</returns>
    private static string RunKey(string owner, string runId)
    {
        return $"run:{owner}:{runId}";
    }

    /// <summary>生成按会话编号隔离的登记键。</summary>
    /// <param name="owner">已经认证的用户名。</param>
    /// <param name="conversationId">会话编号。</param>
    /// <returns>字典登记键。</returns>
    private static string ConversationKey(string owner, int conversationId)
    {
        return $"conversation:{owner}:{conversationId}";
    }
}
