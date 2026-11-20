using System;
using System.Collections.Generic;

namespace StoVictory.Core.Signals;

/// <summary>
/// 信号注册表：以稳定信号 ID 去重，保证同一形态只被处理一次，并支持重启后的恢复查询。
/// </summary>
public sealed class SignalRegistry
{
    private readonly HashSet<string> _processed = new(StringComparer.Ordinal);

    /// <summary>
    /// 尝试注册信号 ID；首次注册返回 true，重复返回 false。
    /// </summary>
    /// <param name="signalId">信号稳定标识。</param>
    /// <returns>首次注册成功返回 true，否则返回 false。</returns>
    /// <exception cref="ArgumentException">signalId 为空或空白时抛出。</exception>
    public bool TryRegister(string signalId) { if (string.IsNullOrWhiteSpace(signalId)) throw new ArgumentException("Signal ID is required.", nameof(signalId)); return _processed.Add(signalId); }

    /// <summary>
    /// 查询信号 ID 是否已注册。
    /// </summary>
    /// <param name="signalId">信号稳定标识。</param>
    /// <returns>已注册时返回 true。</returns>
    public bool Contains(string signalId) => _processed.Contains(signalId);
}
