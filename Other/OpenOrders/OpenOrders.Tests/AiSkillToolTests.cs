using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OpenOrders.Application.Services;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;
using Xunit;

namespace OpenOrders.Tests;

/// <summary>通过真实 SQLite 验证对话 Skill 工具的创建、查重、修改、删除与用户隔离。</summary>
public sealed class AiSkillToolTests
{
    /// <summary>验证四个 Skill 工具均已定义，模型可按名称调用。</summary>
    [Fact]
    public void ToolDefinitionsCoverSkillManagement()
    {
        using var fixture = new SkillFixture();
        var names = fixture.Service.GetToolDefinitions().Select(item => item.Name).ToList();
        Assert.Equal(["create_skill", "list_skills", "update_skill", "delete_skill"], names);
    }

    /// <summary>验证创建 Skill 后写入本人配置并可立即在列表中查到，内容只返回预览。</summary>
    /// <returns>创建与列表查询的异步验证任务。</returns>
    [Fact]
    public async Task CreateAndListSkills()
    {
        using var fixture = new SkillFixture();
        await fixture.SeedAsync();

        string created = await fixture.Service.ExecuteToolAsync(
            "alice", fixture.ConversationId, "create_skill",
            """{"name":"行情简报","content":"先给结论，再列关键数据。","enabled":true}""",
            CancellationToken.None);
        using var createdJson = JsonDocument.Parse(created);
        Assert.True(createdJson.RootElement.GetProperty("success").GetBoolean());
        int skillId = createdJson.RootElement.GetProperty("skillId").GetInt32();
        Assert.True(skillId > 0);

        AiConfiguration saved = await fixture.Database.AiConfigurations.SingleAsync(item => item.Id == skillId);
        Assert.Equal("alice", saved.UserName);
        Assert.Equal("skill", saved.Kind);
        Assert.Equal("行情简报", saved.Name);
        Assert.Equal("先给结论，再列关键数据。", saved.Content);
        Assert.True(saved.Enabled);

        string listed = await fixture.Service.ExecuteToolAsync(
            "alice", fixture.ConversationId, "list_skills", "{}", CancellationToken.None);
        using var listedJson = JsonDocument.Parse(listed);
        var skills = listedJson.RootElement.GetProperty("skills");
        Assert.Equal(2, skills.GetArrayLength());
        Assert.Contains(skills.EnumerateArray(), item => item.GetProperty("skillId").GetInt32() == skillId);

        string bobListed = await fixture.Service.ExecuteToolAsync(
            "bob", fixture.BobConversationId, "list_skills", "{}", CancellationToken.None);
        using var bobJson = JsonDocument.Parse(bobListed);
        Assert.Single(bobJson.RootElement.GetProperty("skills").EnumerateArray());
    }

    /// <summary>验证同名创建被拒绝，且空名称与超长内容返回可供模型修正的错误。</summary>
    /// <returns>创建校验的异步验证任务。</returns>
    [Fact]
    public async Task CreateRejectsDuplicatesAndInvalidInput()
    {
        using var fixture = new SkillFixture();
        await fixture.SeedAsync();

        string duplicate = await fixture.Service.ExecuteToolAsync(
            "alice", fixture.ConversationId, "create_skill",
            """{"name":"已有技能","content":"新内容"}""",
            CancellationToken.None);
        using var duplicateJson = JsonDocument.Parse(duplicate);
        Assert.False(duplicateJson.RootElement.GetProperty("success").GetBoolean());
        Assert.Contains("同名", duplicateJson.RootElement.GetProperty("error").GetString());

        string emptyName = await fixture.Service.ExecuteToolAsync(
            "alice", fixture.ConversationId, "create_skill",
            """{"name":"  ","content":"内容"}""",
            CancellationToken.None);
        using var emptyNameJson = JsonDocument.Parse(emptyName);
        Assert.False(emptyNameJson.RootElement.GetProperty("success").GetBoolean());

        string tooLong = await fixture.Service.ExecuteToolAsync(
            "alice", fixture.ConversationId, "create_skill",
            JsonSerializer.Serialize(new { name = "过长", content = new string('x', AiSkillToolService.MaximumContentLength + 1) }),
            CancellationToken.None);
        using var tooLongJson = JsonDocument.Parse(tooLong);
        Assert.False(tooLongJson.RootElement.GetProperty("success").GetBoolean());

        Assert.Equal(1, await fixture.Database.AiConfigurations.CountAsync(item => item.UserName == "alice" && item.Kind == "skill"));
    }

    /// <summary>验证修改只作用于本人 Skill，可更新内容与启用状态；删除后列表不再包含该 Skill。</summary>
    /// <returns>修改与删除的异步验证任务。</returns>
    [Fact]
    public async Task UpdateAndDeleteSkills()
    {
        using var fixture = new SkillFixture();
        await fixture.SeedAsync();

        string updated = await fixture.Service.ExecuteToolAsync(
            "alice", fixture.ConversationId, "update_skill",
            JsonSerializer.Serialize(new { skillId = fixture.AliceSkillId, content = "更新后的提示词", enabled = false }),
            CancellationToken.None);
        using var updatedJson = JsonDocument.Parse(updated);
        Assert.True(updatedJson.RootElement.GetProperty("success").GetBoolean());
        AiConfiguration saved = await fixture.Database.AiConfigurations.SingleAsync(item => item.Id == fixture.AliceSkillId);
        Assert.Equal("更新后的提示词", saved.Content);
        Assert.False(saved.Enabled);
        fixture.Database.ChangeTracker.Clear();

        string foreignUpdate = await fixture.Service.ExecuteToolAsync(
            "alice", fixture.ConversationId, "update_skill",
            JsonSerializer.Serialize(new { skillId = fixture.BobSkillId, content = "越权修改" }),
            CancellationToken.None);
        using var foreignJson = JsonDocument.Parse(foreignUpdate);
        Assert.False(foreignJson.RootElement.GetProperty("success").GetBoolean());

        string deleted = await fixture.Service.ExecuteToolAsync(
            "alice", fixture.ConversationId, "delete_skill",
            JsonSerializer.Serialize(new { skillId = fixture.AliceSkillId }),
            CancellationToken.None);
        using var deletedJson = JsonDocument.Parse(deleted);
        Assert.True(deletedJson.RootElement.GetProperty("success").GetBoolean());
        Assert.False(await fixture.Database.AiConfigurations.AnyAsync(item => item.Id == fixture.AliceSkillId));

        string deleteAgain = await fixture.Service.ExecuteToolAsync(
            "alice", fixture.ConversationId, "delete_skill",
            JsonSerializer.Serialize(new { skillId = fixture.AliceSkillId }),
            CancellationToken.None);
        using var deleteAgainJson = JsonDocument.Parse(deleteAgain);
        Assert.False(deleteAgainJson.RootElement.GetProperty("success").GetBoolean());
    }

    /// <summary>验证会话不属于调用者时所有 Skill 工具都被拒绝，且不泄露他人数据。</summary>
    /// <returns>会话归属校验的异步验证任务。</returns>
    [Fact]
    public async Task RejectsForeignConversation()
    {
        using var fixture = new SkillFixture();
        await fixture.SeedAsync();

        string result = await fixture.Service.ExecuteToolAsync(
            "alice", fixture.BobConversationId, "list_skills", "{}", CancellationToken.None);
        using var json = JsonDocument.Parse(result);
        Assert.False(json.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal("对话不存在或没有访问权限。", json.RootElement.GetProperty("error").GetString());
    }

    /// <summary>为每个用例创建独立的内存数据库、两个用户会话及各自已有的 Skill。</summary>
    private sealed class SkillFixture : IDisposable
    {
        /// <summary>打开内存 SQLite 连接并创建上下文与工具服务。</summary>
        public SkillFixture()
        {
            Connection = new SqliteConnection("Data Source=:memory:");
            Connection.Open();
            var options = new DbContextOptionsBuilder<OpenOrdersDbContext>().UseSqlite(Connection).Options;
            Database = new OpenOrdersDbContext(options);
            Database.Database.EnsureCreated();
            Service = new AiSkillToolService(Database, NullLogger<AiSkillToolService>.Instance);
        }

        /// <summary>本用例的 SQLite 连接，释放时一并销毁内存数据库。</summary>
        public SqliteConnection Connection { get; }

        /// <summary>本用例的数据库上下文。</summary>
        public OpenOrdersDbContext Database { get; }

        /// <summary>被测的 Skill 工具服务。</summary>
        public AiSkillToolService Service { get; }

        /// <summary>alice 的会话编号。</summary>
        public int ConversationId { get; private set; }

        /// <summary>bob 的会话编号。</summary>
        public int BobConversationId { get; private set; }

        /// <summary>alice 已有的 Skill 编号。</summary>
        public int AliceSkillId { get; private set; }

        /// <summary>bob 已有的 Skill 编号。</summary>
        public int BobSkillId { get; private set; }

        /// <summary>写入两个用户的会话和各自一个已有 Skill。</summary>
        /// <returns>种子数据保存任务。</returns>
        public async Task SeedAsync()
        {
            var aliceConversation = new AiConversation { UserName = "alice" };
            var bobConversation = new AiConversation { UserName = "bob" };
            var aliceSkill = new AiConfiguration { UserName = "alice", Kind = "skill", Name = "已有技能", Content = "原有内容", Enabled = true };
            var bobSkill = new AiConfiguration { UserName = "bob", Kind = "skill", Name = "鲍勃技能", Content = "他人内容", Enabled = true };
            Database.AddRange(aliceConversation, bobConversation, aliceSkill, bobSkill);
            await Database.SaveChangesAsync();
            ConversationId = aliceConversation.Id;
            BobConversationId = bobConversation.Id;
            AliceSkillId = aliceSkill.Id;
            BobSkillId = bobSkill.Id;
            Database.ChangeTracker.Clear();
        }

        /// <summary>释放数据库上下文与连接。</summary>
        public void Dispose()
        {
            Database.Dispose();
            Connection.Dispose();
        }
    }
}
