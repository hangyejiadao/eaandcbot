namespace OpenOrders.Domain.Entities;

public sealed class AiConfiguration
{
    public int Id { get; set; }
    public string UserName { get; set; } = "";
    public string Kind { get; set; } = "provider";
    public string Type { get; set; } = "http";
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public string Model { get; set; } = "";
    public string Secret { get; set; } = "";
    public string Content { get; set; } = "";
    public bool Enabled { get; set; } = true;
}

public sealed class AiConversation
{
    public int Id { get; set; }
    public string UserName { get; set; } = "";
    public string Title { get; set; } = "新对话";
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public List<AiMessage> Messages { get; set; } = [];
}

public sealed class AiMessage
{
    public int Id { get; set; }
    public int AiConversationId { get; set; }
    public string Role { get; set; } = "user";
    public string Content { get; set; } = "";
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}
