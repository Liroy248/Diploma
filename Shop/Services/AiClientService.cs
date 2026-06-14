using System.Text;
using System.Text.Json;
using Shop.Controllers.Models;

namespace Shop.Services;

public interface IAiClientService
{
    Task<AiChatResponse> SendMessageAsync(string message, List<AiChatMessage>? history = null, string? systemPrompt = null);
}

public class AiClientService : IAiClientService
{
    private readonly HttpClient _http;
    private readonly ILogger<AiClientService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public AiClientService(HttpClient http, ILogger<AiClientService> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<AiChatResponse> SendMessageAsync(string message, List<AiChatMessage>? history = null, string? systemPrompt = null)
    {
        try
        {
            var payload = new
            {
                message,
                history = history ?? new List<AiChatMessage>(),
                systemPrompt
            };

            var json = JsonSerializer.Serialize(payload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _http.PostAsync("api/chat", content);
            response.EnsureSuccessStatusCode();

            var body = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<AiChatResponse>(body, JsonOptions)
                   ?? new AiChatResponse { Success = false, Error = "Empty response" };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AI API call failed");
            return new AiChatResponse { Success = false, Error = ex.Message };
        }
    }
}
