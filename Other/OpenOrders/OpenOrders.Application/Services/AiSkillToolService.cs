using System.Text.Json;
using BotSharp.Abstraction.Functions.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>在用户表隔离下实现对话 Skill 工具，与配置管理页共用同一份 Skill 配置数据。</summary>
/// <param name="database">保存会话与配置的数据库上下文。</param>
/// <param name="logger">记录工具参数异常及完整堆栈的诊断日志。</param>
public sealed class AiSkillToolService(
    OpenOrdersDbContext database,
    ILogger<AiSkillToolService> logger) : IAiSkillToolService
{
    /// <summary>Skill 名称允许的最大长度，与配置管理页保存校验一致。</summary>
    public const int MaximumNameLength = 100;

    /// <summary>Skill 提示词允许的最大长度，与配置管理页保存校验一致。</summary>
    public const int MaximumContentLength = 32000;

    /// <summary>列表结果中每个 Skill 的内容预览长度，避免把完整提示词塞回模型上下文。</summary>
    private const int ContentPreviewLength = 200;

    /// <summary>获取本轮独享的 Skill 管理工具定义，调用方负责释放 JSON 文档。</summary>
    /// <returns>创建、查询、修改和删除工具的定义。</returns>
    public IReadOnlyList<FunctionDef> GetToolDefinitions()
    {
        return AiSkillToolDefinitions.Create();
    }

    /// <summary>在已认证对话上下文中处理模型工具调用，参数错误以 JSON 返回供模型修正。</summary>
    /// <param name="owner">当前用户名。</param>
    /// <param name="conversationId">已持久化的原对话编号。</param>
    /// <param name="name">固定工具名称。</param>
    /// <param name="arguments">工具 JSON 参数。</param>
    /// <param name="cancellationToken">本轮取消标记。</param>
    /// <returns>成功回执或不含凭证的错误 JSON。</returns>
    public async Task<string> ExecuteToolAsync(
        string owner, int conversationId, string name, string arguments, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(owner) || !await database.AiConversations.AnyAsync(
            item => item.Id == conversationId && item.UserName == owner, cancellationToken))
        {
            return JsonSerializer.Serialize(new { success = false, error = "对话不存在或没有访问权限。" });
        }

        try
        {
            using var json = JsonDocument.Parse(string.IsNullOrWhiteSpace(arguments) ? "{}" : arguments);
            if (json.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException("Skill 参数必须是 JSON 对象。");
            }

            switch (name)
            {
                case "create_skill":
                    return await CreateSkillAsync(owner, json.RootElement, cancellationToken);
                case "list_skills":
                    var skills = await database.AiConfigurations.AsNoTracking()
                        .Where(item => item.UserName == owner && item.Kind == "skill")
                        .OrderBy(item => item.Id)
                        .ToListAsync(cancellationToken);
                    return JsonSerializer.Serialize(new
                    {
                        success = true,
                        skills = skills.Select(item => new
                        {
                            skillId = item.Id,
                            item.Name,
                            item.Enabled,
                            contentLength = item.Content.Length,
                            contentPreview = item.Content.Length <= ContentPreviewLength
                                ? item.Content
                                : item.Content[..ContentPreviewLength]
                        })
                    });
                case "update_skill":
                    return await UpdateSkillAsync(owner, json.RootElement, cancellationToken);
                case "delete_skill":
                    var skillId = ReadSkillId(json.RootElement);
                    var deleted = await DeleteSkillAsync(owner, skillId, cancellationToken);
                    return JsonSerializer.Serialize(new
                    {
                        success = deleted,
                        skillId,
                        message = deleted ? "Skill 已删除。" : "Skill 不存在或没有访问权限。"
                    });
                default:
                    throw new ArgumentException("未知的 Skill 工具。");
            }
        }
        catch (JsonException exception)
        {
            logger.LogError(exception, "Skill 工具参数 JSON 无法解析，用户={UserName}，函数={FunctionName}", owner, name);
            return JsonSerializer.Serialize(new { success = false, error = "Skill 参数不是有效的 JSON 或字段类型不正确。" });
        }
        catch (ArgumentException exception)
        {
            logger.LogError(exception, "Skill 工具参数无效，用户={UserName}，函数={FunctionName}", owner, name);
            return JsonSerializer.Serialize(new { success = false, error = exception.Message });
        }
    }

    /// <summary>为当前用户新建 Skill，名称在本人 Skill 内唯一，规则与配置管理页保存一致。</summary>
    /// <param name="owner">当前用户名。</param>
    /// <param name="input">包含名称、提示词和可选启用状态的工具参数。</param>
    /// <param name="cancellationToken">数据库操作取消标记。</param>
    /// <returns>包含新 Skill 编号的成功回执 JSON。</returns>
    /// <exception cref="ArgumentException">名称或内容不合规，或已存在同名 Skill 时抛出。</exception>
    private async Task<string> CreateSkillAsync(string owner, JsonElement input, CancellationToken cancellationToken)
    {
        var name = ReadRequiredName(input);
        var content = ReadRequiredContent(input);
        var enabled = ReadOptionalBoolean(input, "enabled") ?? true;
        var duplicate = await database.AiConfigurations.AnyAsync(
            item => item.UserName == owner && item.Kind == "skill" && item.Name == name, cancellationToken);
        if (duplicate)
        {
            throw new ArgumentException($"已存在同名的 Skill“{name}”，请换一个名称，或用 update_skill 修改它。");
        }

        var skill = new AiConfiguration
        {
            UserName = owner,
            Kind = "skill",
            Type = "http",
            Name = name,
            Content = content,
            Enabled = enabled
        };
        database.AiConfigurations.Add(skill);
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("用户 {UserName} 通过对话创建了 Skill {SkillId}。", owner, skill.Id);
        return JsonSerializer.Serialize(new
        {
            success = true,
            skillId = skill.Id,
            skill.Name,
            skill.Enabled,
            message = "Skill 已创建，可在网站配置管理的 Skill 列表中查看，也可在后续对话中选用。"
        });
    }

    /// <summary>修改当前用户的一个 Skill，只更新参数中提供的字段。</summary>
    /// <param name="owner">当前用户名。</param>
    /// <param name="input">包含 Skill 编号及可选新名称、新内容或启用状态的工具参数。</param>
    /// <param name="cancellationToken">数据库操作取消标记。</param>
    /// <returns>包含修改后摘要的成功回执 JSON。</returns>
    /// <exception cref="ArgumentException">未提供任何修改字段、字段不合规或目标不存在时抛出。</exception>
    private async Task<string> UpdateSkillAsync(string owner, JsonElement input, CancellationToken cancellationToken)
    {
        var skillId = ReadSkillId(input);
        var skill = await database.AiConfigurations.FirstOrDefaultAsync(
            item => item.Id == skillId && item.UserName == owner && item.Kind == "skill", cancellationToken)
            ?? throw new ArgumentException("Skill 不存在或没有访问权限。");
        var changed = false;
        if (input.TryGetProperty("name", out var nameElement) && nameElement.ValueKind != JsonValueKind.Null)
        {
            var name = ReadRequiredName(input);
            var duplicate = await database.AiConfigurations.AnyAsync(
                item => item.UserName == owner && item.Kind == "skill" && item.Id != skillId && item.Name == name,
                cancellationToken);
            if (duplicate)
            {
                throw new ArgumentException($"已存在同名的 Skill“{name}”，请换一个名称。");
            }

            skill.Name = name;
            changed = true;
        }

        if (input.TryGetProperty("content", out var contentElement) && contentElement.ValueKind != JsonValueKind.Null)
        {
            skill.Content = ReadRequiredContent(input);
            changed = true;
        }

        if (ReadOptionalBoolean(input, "enabled") is bool enabled)
        {
            skill.Enabled = enabled;
            changed = true;
        }

        if (!changed)
        {
            throw new ArgumentException("请至少提供要修改的名称、内容或启用状态。");
        }

        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("用户 {UserName} 通过对话修改了 Skill {SkillId}。", owner, skill.Id);
        return JsonSerializer.Serialize(new
        {
            success = true,
            skillId = skill.Id,
            skill.Name,
            skill.Enabled,
            message = "Skill 已更新。"
        });
    }

    /// <summary>删除当前用户的一个 Skill；不存在或不属于本人时返回 false 而不是抛出异常。</summary>
    /// <param name="owner">当前用户名。</param>
    /// <param name="skillId">要删除的 Skill 编号。</param>
    /// <param name="cancellationToken">数据库操作取消标记。</param>
    /// <returns>实际删除了一条记录时为 true。</returns>
    private async Task<bool> DeleteSkillAsync(string owner, int skillId, CancellationToken cancellationToken)
    {
        var skill = await database.AiConfigurations.FirstOrDefaultAsync(
            item => item.Id == skillId && item.UserName == owner && item.Kind == "skill", cancellationToken);
        if (skill is null)
        {
            return false;
        }

        database.AiConfigurations.Remove(skill);
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("用户 {UserName} 通过对话删除了 Skill {SkillId}。", owner, skillId);
        return true;
    }

    /// <summary>读取并校验 Skill 编号参数，必须是正整数。</summary>
    /// <param name="input">工具参数对象。</param>
    /// <returns>有效的 Skill 编号。</returns>
    /// <exception cref="ArgumentException">缺少编号或编号不是正整数时抛出。</exception>
    private static int ReadSkillId(JsonElement input)
    {
        if (!input.TryGetProperty("skillId", out var value) || !value.TryGetInt32(out var skillId) || skillId <= 0)
        {
            throw new ArgumentException("skillId 必须是创建或查询工具返回的正整数编号。");
        }

        return skillId;
    }

    /// <summary>读取必填的名称参数，去除首尾空白后校验非空且不超过上限。</summary>
    /// <param name="input">工具参数对象。</param>
    /// <returns>规范化后的 Skill 名称。</returns>
    /// <exception cref="ArgumentException">名称缺失、为空或过长时抛出。</exception>
    private static string ReadRequiredName(JsonElement input)
    {
        var name = ReadString(input, "name").Trim();
        if (name.Length == 0 || name.Length > MaximumNameLength)
        {
            throw new ArgumentException($"Skill 名称必填且最多 {MaximumNameLength} 字。");
        }

        return name;
    }

    /// <summary>读取必填的提示词参数，校验非空且不超过上限。</summary>
    /// <param name="input">工具参数对象。</param>
    /// <returns>模型提交的提示词原文。</returns>
    /// <exception cref="ArgumentException">内容缺失、为空或过长时抛出。</exception>
    private static string ReadRequiredContent(JsonElement input)
    {
        var content = ReadString(input, "content");
        if (string.IsNullOrWhiteSpace(content) || content.Length > MaximumContentLength)
        {
            throw new ArgumentException($"Skill 内容必填且最多 {MaximumContentLength} 字。");
        }

        return content;
    }

    /// <summary>读取可选的布尔参数，缺失或为 null 时返回 null，类型不符时视为参数错误。</summary>
    /// <param name="input">工具参数对象。</param>
    /// <param name="name">参数名称。</param>
    /// <returns>参数值；未提供时为 null。</returns>
    /// <exception cref="ArgumentException">参数存在但不是布尔值时抛出。</exception>
    private static bool? ReadOptionalBoolean(JsonElement input, string name)
    {
        if (!input.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw new ArgumentException($"{name} 必须是布尔值。")
        };
    }

    /// <summary>读取字符串参数，缺失时返回空字符串，类型不符时视为参数错误。</summary>
    /// <param name="input">工具参数对象。</param>
    /// <param name="name">参数名称。</param>
    /// <returns>参数字符串值；缺失或 null 时为空字符串。</returns>
    /// <exception cref="ArgumentException">参数存在但不是字符串时抛出。</exception>
    private static string ReadString(JsonElement input, string name)
    {
        if (!input.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return "";
        }

        return value.ValueKind == JsonValueKind.String ? value.GetString()! : throw new ArgumentException($"{name} 必须是字符串。");
    }
}
