namespace MyApp.AI.Models;

// ── Входящий запрос от Razor-сайта ──────────────────────────────────────────

public class ChatRequest
{
    /// <summary>Текст пользователя (команда или вопрос)</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>История диалога (опционально, для контекста)</summary>
    public List<ChatMessage> History { get; set; } = new();

    /// <summary>Системный промпт (если нужно переопределить)</summary>
    public string? SystemPrompt { get; set; }
}

public class ChatMessage
{
    public string Role { get; set; } = "user"; // "user" | "assistant"
    public string Content { get; set; } = string.Empty;
}

// ── Ответ обратно в Razor-сайт ───────────────────────────────────────────────

public class ChatResponse
{
    public bool Success { get; set; }
    public string? Error { get; set; }

    /// <summary>Тип ответа: "answer" | "command" | "error"</summary>
    public string Type { get; set; } = "answer";

    /// <summary>Текст ответа для отображения пользователю</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Структурированные данные (если Type == "command")</summary>
    public CommandPayload? Command { get; set; }

    public int TokensUsed { get; set; }
}

public class CommandPayload
{
    /// <summary>Название команды: "search", "filter", "export", "navigate", ...</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>Параметры команды в виде словаря</summary>
    public Dictionary<string, string> Params { get; set; } = new();

    /// <summary>Уверенность модели 0.0 – 1.0</summary>
    public float Confidence { get; set; }
}

// ── Внутренние модели для Groq API ───────────────────────────────────────────

public class GroqRequest
{
    public string Model { get; set; } = string.Empty;
    public List<GroqMessage> Messages { get; set; } = new();
    public ResponseFormat? ResponseFormat { get; set; }
    public int MaxTokens { get; set; } = 1024;
    public float Temperature { get; set; } = 0.7f;
}

public class GroqMessage
{
    public string Role { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
}

public class ResponseFormat
{
    public string Type { get; set; } = "json_object";
}

public class GroqResponse
{
    public List<GroqChoice> Choices { get; set; } = new();
    public GroqUsage? Usage { get; set; }
}

public class GroqChoice
{
    public GroqMessage Message { get; set; } = new();
}

public class GroqUsage
{
    public int TotalTokens { get; set; }
}
