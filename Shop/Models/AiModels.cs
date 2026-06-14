namespace Shop.Controllers.Models;

public class AiChatMessage
{
    public string Role { get; set; } = "user";
    public string Content { get; set; } = string.Empty;
}

public class AiChatResponse
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public string Type { get; set; } = "answer";   // "answer" | "command" | "error"
    public string Text { get; set; } = string.Empty;
    public AiCommandPayload? Command { get; set; }
    public int TokensUsed { get; set; }
}

public class AiCommandPayload
{
    public string Action { get; set; } = string.Empty;
    public Dictionary<string, string> Params { get; set; } = new();
    public float Confidence { get; set; }
}
