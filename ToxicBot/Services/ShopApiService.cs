// ================================================================
//  ShopApiService.cs — клієнт для Shop API
// ================================================================

using Microsoft.Extensions.Configuration;
using System.Net.Http.Json;
using System.Text.Json;

namespace ToxicBot.Services;

public class ShopApiService
{
    private readonly HttpClient _http;
    private readonly string _botSecret;
    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public ShopApiService(HttpClient http, IConfiguration config)
    {
        _http = http;
        _botSecret = config["ShopApi:BotSecret"] ?? "";
        _http.DefaultRequestHeaders.Add("X-Bot-Secret", _botSecret);
    }

    // Верифікація токена авторизації (/Bot/VerifyToken)
    public async Task<BotUserDto?> VerifyTokenAsync(string token)
    {
        try
        {
            var resp = await _http.GetAsync($"Bot/VerifyToken?token={Uri.EscapeDataString(token)}");
            if (!resp.IsSuccessStatusCode) return null;
            return await resp.Content.ReadFromJsonAsync<BotUserDto>(_json);
        }
        catch { return null; }
    }

    // Пошук товарів (/Bot/SearchProducts)
    public async Task<List<BotProductDto>> SearchProductsAsync(string query, int max = 5)
    {
        try
        {
            var resp = await _http.GetAsync(
                $"Bot/SearchProducts?q={Uri.EscapeDataString(query)}&max={max}");
            if (!resp.IsSuccessStatusCode) return new();
            return await resp.Content.ReadFromJsonAsync<List<BotProductDto>>(_json) ?? new();
        }
        catch { return new(); }
    }

    // Категорії (/Bot/Categories)
    public async Task<List<BotCategoryDto>> GetCategoriesAsync()
    {
        try
        {
            var resp = await _http.GetAsync("Bot/Categories");
            if (!resp.IsSuccessStatusCode) return new();
            return await resp.Content.ReadFromJsonAsync<List<BotCategoryDto>>(_json) ?? new();
        }
        catch { return new(); }
    }

    // Питомці користувача (/Bot/MyPets)
    public async Task<List<BotPetDto>> GetPetsAsync(int userId)
    {
        try
        {
            var resp = await _http.GetAsync($"Bot/MyPets?userId={userId}");
            if (!resp.IsSuccessStatusCode) return new();
            return await resp.Content.ReadFromJsonAsync<List<BotPetDto>>(_json) ?? new();
        }
        catch { return new(); }
    }

    // Замовлення користувача (/Bot/MyOrders)
    public async Task<List<BotOrderDto>> GetOrdersAsync(int userId)
    {
        try
        {
            var resp = await _http.GetAsync($"Bot/MyOrders?userId={userId}");
            if (!resp.IsSuccessStatusCode) return new();
            return await resp.Content.ReadFromJsonAsync<List<BotOrderDto>>(_json) ?? new();
        }
        catch { return new(); }
    }

    // Прив'язка Telegram до акаунту (/Bot/LinkTelegram)
    public async Task<bool> LinkTelegramAsync(int userId, long chatId, string? username)
    {
        try
        {
            var resp = await _http.PostAsJsonAsync("Bot/LinkTelegram", new
            {
                userId,
                telegramChatId = chatId,
                telegramUsername = username
            });
            return resp.IsSuccessStatusCode;
        }
        catch { return false; }
    }
}

// ── DTOs ─────────────────────────────────────────────────────────
public class BotUserDto
{
    public int UserID { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
}

public class BotProductDto
{
    public int ProductID { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public decimal Price { get; set; }
    public string? ImageUrl { get; set; }
    public string Url { get; set; } = "";
    public int Stock { get; set; }
}

public class BotCategoryDto
{
    public int CategoryID { get; set; }
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
}

public class BotPetDto
{
    public int PetID { get; set; }
    public string Name { get; set; } = "";
    public string Species { get; set; } = "";
    public string? Breed { get; set; }
    public decimal? WeightKg { get; set; }
    public string? Notes { get; set; }
    public string? NotesAiSummary { get; set; }
}

public class BotOrderDto
{
    public int OrderID { get; set; }
    public string OrderNumber { get; set; } = "";
    public string Status { get; set; } = "";
    public decimal Total { get; set; }
    public DateTime CreatedAt { get; set; }
}