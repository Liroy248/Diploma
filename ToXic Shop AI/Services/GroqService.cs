using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MyApp.AI.Models;

namespace MyApp.AI.Services;

public interface IGroqService
{
    Task<ChatResponse> ChatAsync(ChatRequest request);
}

public class GroqService : IGroqService
{
    private readonly HttpClient _http;
    private readonly IConfiguration _config;
    private readonly ILogger<GroqService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    // Системный промпт по умолчанию — модель всегда отвечает в JSON
    private const string DefaultSystemPrompt = """
        You are a helpful assistant integrated into a web application.
        ALWAYS respond in valid JSON with this exact structure:
        {
          "type": "answer" | "command",
          "text": "human-readable response text",
          "command": {
            "action": "action_name",
            "params": { "key": "value" },
            "confidence": 0.95
          }
        }
        - Use "type": "answer" for regular questions and conversations.
        - Use "type": "command" when user wants to DO something (search, filter, export, navigate, etc.).
        - The "command" field is ONLY required when type is "command", otherwise omit it.
        - "text" is always required — a friendly, concise message to show the user.
        - Respond in the same language the user writes in.
        """;

    public GroqService(HttpClient http, IConfiguration config, ILogger<GroqService> logger)
    {
        _http = http;
        _config = config;
        _logger = logger;
    }

    public async Task<ChatResponse> ChatAsync(ChatRequest request)
    {
        try
        {
            var model = _config["Groq:Model"] ?? "llama-3.3-70b-versatile";
            var systemPrompt = request.SystemPrompt ?? DefaultSystemPrompt;

            // Собираем сообщения: system + история + текущий запрос
            var messages = new List<GroqMessage>
            {
                new() { Role = "system", Content = systemPrompt }
            };

            foreach (var h in request.History)
                messages.Add(new() { Role = h.Role, Content = h.Content });

            messages.Add(new() { Role = "user", Content = request.Message });

            var groqRequest = new GroqRequest
            {
                Model = model,
                Messages = messages,
                ResponseFormat = new ResponseFormat { Type = "json_object" },
                MaxTokens = 1024,
                Temperature = 0.7f
            };

            var json = JsonSerializer.Serialize(groqRequest, JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var httpResponse = await _http.PostAsync("openai/v1/chat/completions", content);
            httpResponse.EnsureSuccessStatusCode();

            var responseBody = await httpResponse.Content.ReadAsStringAsync();
            var groqResponse = JsonSerializer.Deserialize<GroqResponse>(responseBody, JsonOptions);

            var rawContent = groqResponse?.Choices.FirstOrDefault()?.Message.Content
                             ?? throw new Exception("Empty response from Groq");

            // Парсим структурированный JSON-ответ модели
            var parsed = ParseAiResponse(rawContent);
            parsed.TokensUsed = groqResponse.Usage?.TotalTokens ?? 0;

            return parsed;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Groq API call failed");
            return new ChatResponse
            {
                Success = false,
                Error = ex.Message,
                Type = "error",
                Text = "Произошла ошибка при обращении к AI."
            };
        }
    }

    private static ChatResponse ParseAiResponse(string rawJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            var root = doc.RootElement;

            var type = root.TryGetProperty("type", out var t) ? t.GetString() ?? "answer" : "answer";
            var text = root.TryGetProperty("text", out var tx) ? tx.GetString() ?? "" : "";

            CommandPayload? command = null;
            if (type == "command" && root.TryGetProperty("command", out var cmd))
            {
                var action = cmd.TryGetProperty("action", out var a) ? a.GetString() ?? "" : "";
                var confidence = cmd.TryGetProperty("confidence", out var c) ? c.GetSingle() : 0f;
                var @params = new Dictionary<string, string>();

                if (cmd.TryGetProperty("params", out var p))
                    foreach (var prop in p.EnumerateObject())
                        @params[prop.Name] = prop.Value.ToString();

                command = new CommandPayload { Action = action, Params = @params, Confidence = confidence };
            }

            return new ChatResponse
            {
                Success = true,
                Type = type,
                Text = text,
                Command = command
            };
        }
        catch
        {
            // Если модель всё же не вернула JSON — просто текст
            return new ChatResponse
            {
                Success = true,
                Type = "answer",
                Text = rawJson
            };
        }
    }
}
