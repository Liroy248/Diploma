// ================================================================
//  AiBotService.cs — AI клієнт для бота
// ================================================================

using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ToxicBot.Services;

public class AiBotService
{
    private readonly HttpClient _http;
    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public AiBotService(HttpClient http)
    {
        _http = http;
    }

    public async Task<AiBotResponse> SendAsync(
        string message,
        List<SessionMessage> history,
        string? systemPrompt = null)
    {
        try
        {
            var payload = new
            {
                message,
                history = history.Select(h => new { role = h.Role, content = h.Content }).ToList(),
                systemPrompt
            };

            var resp = await _http.PostAsJsonAsync("api/chat", payload);
            if (!resp.IsSuccessStatusCode)
                return new AiBotResponse { Success = false, Error = $"HTTP {resp.StatusCode}" };

            var body = await resp.Content.ReadAsStringAsync();
            var data = JsonSerializer.Deserialize<AiBotResponse>(body, _json);
            return data ?? new AiBotResponse { Success = false, Error = "Empty response" };
        }
        catch (Exception ex)
        {
            return new AiBotResponse { Success = false, Error = ex.Message };
        }
    }
}

public class AiBotResponse
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public string Type { get; set; } = "answer";
    public string Text { get; set; } = "";
    public AiBotCommand? Command { get; set; }
}

public class AiBotCommand
{
    public string Action { get; set; } = "";
    public Dictionary<string, string> Params { get; set; } = new();
}