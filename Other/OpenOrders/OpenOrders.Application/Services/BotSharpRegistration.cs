using BotSharp.Abstraction.Agents;
using BotSharp.Abstraction.Agents.Settings;
using BotSharp.Abstraction.Conversations;
using BotSharp.Abstraction.Conversations.Settings;
using BotSharp.Abstraction.MLTasks;
using BotSharp.Abstraction.MLTasks.Settings;
using BotSharp.Abstraction.Repositories;
using BotSharp.Abstraction.Repositories.Settings;
using BotSharp.Abstraction.Routing;
using BotSharp.Abstraction.Routing.Settings;
using BotSharp.Abstraction.Users;
using BotSharp.Core;
using BotSharp.Core.Agents.Services;
using BotSharp.Core.Conversations.Services;
using BotSharp.Core.Infrastructures;
using BotSharp.Core.Repository;
using BotSharp.Core.Routing;
using BotSharp.Core.Users.Services;
using BotSharp.Plugin.OpenAI.Settings;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace OpenOrders.Application.Services;

/// <summary>在现有 Cookie 认证和 SQLite 会话存储上注册 BotSharp 原生代理、模板及状态服务。</summary>
public static class BotSharpRegistration
{
    /// <summary>注册实际参与对话的 BotSharp 服务，不启用独立管理 API 或改变网站认证。</summary>
    /// <param name="services">应用服务集合。</param>
    /// <param name="dataDirectory">BotSharp 辅助文件的绝对路径。</param>
    /// <returns>配置完成的服务集合。</returns>
    public static IServiceCollection AddOpenOrdersBotSharp(this IServiceCollection services, string dataDirectory)
    {
        var configuration = new ConfigurationBuilder().Build();
        services.AddBotSharpCore(configuration);
        services.AddHttpContextAccessor();
        services.AddScoped<IUserIdentity, UserIdentity>();
        services.AddSingleton(new AgentSettings());
        services.AddSingleton(new ConversationSetting());
        services.AddSingleton(new RoutingSettings());
        services.AddSingleton(new OpenAiSettings());
        services.AddSingleton(new BotSharpDatabaseSettings
        {
            Default = "FileRepository",
            FileRepository = Path.GetFullPath(dataDirectory)
        });
        services.AddScoped<IBotSharpRepository, FileRepository>();
        services.AddScoped<IAgentService, AgentService>();
        services.AddScoped<IConversationStateService, ConversationStateService>();
        services.AddScoped<IConversationStorage, ConversationStorage>();
        services.AddScoped<IConversationService, ConversationService>();
        services.AddScoped<IRoutingContext, RoutingContext>();
        services.AddScoped<ILlmProviderService, LlmProviderService>();
        services.AddScoped<List<LlmProviderSetting>>();
        services.AddScoped<BotSharpCompletionProvider>();
        services.AddSingleton<AiChatRunRegistry>();
        services.TryAddScoped<IAiEmailTransport, AiEmailTransport>();
        services.AddScoped<AiEmailService>();
        services.AddScoped<AiModelMultimodalProbeService>();
        services.AddScoped<IAiSkillToolService, AiSkillToolService>();
        services.AddScoped<BotSharpChatService>();
        return services;
    }
}
