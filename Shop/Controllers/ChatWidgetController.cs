// ================================================================
//  ChatWidgetController.cs  —  ToXic shop
//  AI чат-помічник з tool calling (пошук товарів, категорії, питомці)
// ================================================================

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.Controllers.Models;
using Shop.Data;
using Shop.Services;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Shop.Controllers;

public class ChatWidgetController : Controller
{
    private readonly eComerceDbContext _db;
    private readonly IAiClientService _ai;

    public ChatWidgetController(eComerceDbContext db, IAiClientService ai)
    {
        _db = db;
        _ai = ai;
    }

    private int? CurrentUserId =>
        User.Identity?.IsAuthenticated == true
            ? int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!)
            : null;

    // ── POST /ChatWidget/Send ────────────────────────────────────
    [HttpPost]
    public async Task<IActionResult> Send([FromBody] ChatWidgetRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Message))
            return Json(new { success = false, error = "Порожнє повідомлення" });

        // Системний промпт
        var systemPrompt = BuildSystemPrompt();

        // Формуємо повідомлення з урахуванням історії
        var messages = new List<AiChatMessage>();
        foreach (var h in (req.History ?? new List<WidgetHistoryItem>()).TakeLast(20))
        {
            messages.Add(new AiChatMessage { Role = h.Role, Content = h.Content });
        }
        messages.Add(new AiChatMessage { Role = "user", Content = req.Message });

        // Перший виклик AI
        var firstResponse = await _ai.SendMessageAsync(
            req.Message, messages.SkipLast(1).ToList(), systemPrompt);

        if (!firstResponse.Success)
            return Json(new { success = false, error = firstResponse.Error });

        // Обробляємо команди (tool calls)
        string finalText;
        List<object>? productCards = null;

        if (firstResponse.Type == "command" && firstResponse.Command != null)
        {
            var toolResult = await ExecuteTool(firstResponse.Command);

            // Другий виклик — AI формулює відповідь на основі результатів інструменту
            var toolContext = $@"
                Результат виконання інструменту '{firstResponse.Command.Action}':
                {toolResult.Text}
                
                На основі цих даних дай корисну відповідь користувачу.
                Якщо знайдені товари — коротко опиши їх і порекомендуй найбільш підходящі.
                ЗАВЖДИ відповідай в JSON: {{""type"":""answer"",""text"":""...""}}
                ";

            messages.Add(new AiChatMessage { Role = "assistant", Content = firstResponse.Text });
            var secondResponse = await _ai.SendMessageAsync(toolContext, messages, systemPrompt);

            finalText = secondResponse.Success ? secondResponse.Text : firstResponse.Text;
            productCards = toolResult.Products;
        }
        else
        {
            finalText = firstResponse.Text;
        }

        return Json(new
        {
            success = true,
            text = finalText,
            products = productCards
        });
    }

    // ── Виконання інструментів ───────────────────────────────────
    private async Task<ToolResult> ExecuteTool(AiCommandPayload cmd)
    {
        return cmd.Action switch
        {
            "search_products" => await ToolSearchProducts(cmd),
            "get_categories" => await ToolGetCategories(),
            "get_pet_info" => await ToolGetPetInfo(),
            _ => new ToolResult { Text = "Невідомий інструмент" }
        };
    }

    private async Task<ToolResult> ToolSearchProducts(AiCommandPayload cmd)
    {
        var query = cmd.Params.GetValueOrDefault("query") ?? "";
        var catSlug = cmd.Params.GetValueOrDefault("categorySlug");
        var maxStr = cmd.Params.GetValueOrDefault("maxResults") ?? "6";
        var max = int.TryParse(maxStr, out var m) ? Math.Min(m, 10) : 6;

        var q = _db.Products
            .Include(p => p.Category)
            .Include(p => p.ProductVariants)
                .ThenInclude(v => v.ProductImages)
            .Include(p => p.ProductVariants)
                .ThenInclude(v => v.VariantAttributeValues)
                    .ThenInclude(vav => vav.Attribute)
            .Include(p => p.ProductVariants)
                .ThenInclude(v => v.VariantAttributeValues)
                    .ThenInclude(vav => vav.Option)
            .Where(p => p.Category.IsActive == true)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(query))
            q = q.Where(p =>
                p.Name.Contains(query) ||
                (p.TechnicalDescription != null && p.TechnicalDescription.Contains(query)) ||
                p.Category.Name.Contains(query));

        if (!string.IsNullOrWhiteSpace(catSlug))
        {
            var cat = await _db.Categories
                .FirstOrDefaultAsync(c => c.Slug == catSlug && c.IsActive == true);
            if (cat != null)
                q = q.Where(p => p.CategoryID == cat.CategoryID);
        }

        var products = await q.Take(max).ToListAsync();

        if (!products.Any())
            return new ToolResult { Text = "Товарів не знайдено за вашим запитом." };

        var productDtos = products.Select(p =>
        {
            var v = p.ProductVariants.FirstOrDefault();
            var image = v?.ProductImages
                .OrderByDescending(i => i.IsPrimary == true)
                .Select(i => "/photos/" + i.ImageURL)
                .FirstOrDefault();
            var price = v?.Price ?? 0;
            var attrs = v?.VariantAttributeValues
                .Where(vav => vav.Attribute?.IsGrouping == true)
                .Select(vav => vav.Option?.Value)
                .Where(x => x != null)
                .ToList();

            return new ChatProductDto
            {
                ProductID = p.ProductID,
                Name = p.Name,
                Category = p.Category?.Name ?? "",
                Price = price,
                ImageUrl = image,
                VariantID = v?.VariantID ?? 0,
                Stock = v?.StockQuantity ?? 0,
                AttrsDesc = attrs?.Any() == true ? string.Join(" · ", attrs) : null,
                Url = $"/Shop/Product/{p.ProductID}"
            };
        }).ToList();

        var textSummary = $"Знайдено {products.Count} товарів: " +
            string.Join(", ", productDtos.Select(p => $"{p.Name} ({p.Price:N0} ₴)"));

        return new ToolResult
        {
            Text = textSummary,
            Products = productDtos.Cast<object>().ToList()
        };
    }

    private async Task<ToolResult> ToolGetCategories()
    {
        var cats = await _db.Categories
            .Where(c => c.IsActive == true && c.ParentCategoryID == null)
            .OrderBy(c => c.Name)
            .Select(c => new { c.Name, c.Slug })
            .ToListAsync();

        var text = "Категорії магазину: " +
            string.Join(", ", cats.Select(c => $"{c.Name} (slug: {c.Slug})"));

        return new ToolResult { Text = text };
    }

    private async Task<ToolResult> ToolGetPetInfo()
    {
        if (!CurrentUserId.HasValue)
            return new ToolResult { Text = "Користувач не авторизований. Інформація про питомців недоступна." };

        var pets = await _db.Pets
            .Where(p => p.UserID == CurrentUserId.Value && p.IsActive)
            .ToListAsync();

        if (!pets.Any())
            return new ToolResult { Text = "У користувача немає зареєстрованих питомців." };

        var text = "Питомці користувача: " + string.Join("; ", pets.Select(p =>
            $"{p.Name} ({p.Species}" +
            (string.IsNullOrEmpty(p.Breed) ? "" : $", {p.Breed}") +
            (p.WeightKg.HasValue ? $", {p.WeightKg} кг" : "") +
            (!string.IsNullOrEmpty(p.NotesAiSummary ?? p.Notes) ? $", нотатки: {p.NotesAiSummary ?? p.Notes}" : "") +
            ")"));

        return new ToolResult { Text = text };
    }

    private string BuildSystemPrompt() => """
        Ти — AI-помічник інтернет-магазину ToXic Shop, магазину товарів для домашніх тварин.
        Ти дружній, корисний і відповідаєш ТІЛЬКИ українською мовою.
        
        Твої можливості (використовуй інструменти коли потрібно):
        - Пошук товарів у каталозі
        - Отримання списку категорій
        - Отримання інформації про питомців користувача (якщо авторизований)
        - Рекомендації товарів на основі породи, виду та особливостей питомця
        
        ЗАВЖДИ відповідай в JSON форматі:
        {"type": "answer", "text": "твоя відповідь"}
        
        Коли потрібно виконати пошук або отримати дані, використовуй:
        {"type": "command", "text": "коротке пояснення що робиш", "command": {"action": "назва_інструменту", "params": {"ключ": "значення"}, "confidence": 0.95}}
        
        Доступні інструменти:
        - search_products: params: query (рядок пошуку), categorySlug (опційно), maxResults (число, макс 10)
        - get_categories: без параметрів
        - get_pet_info: без параметрів (повертає питомців авторизованого користувача)
        
        Не вигадуй товари яких немає — використовуй search_products для отримання реальних даних.
        Будь конкретним і корисним. Якщо питання не стосується магазину чи тварин — ввічливо скеруй до теми магазину.
        """;
}

// ── DTOs ─────────────────────────────────────────────────────────
public class ChatWidgetRequest
{
    public string Message { get; set; } = "";
    public List<WidgetHistoryItem>? History { get; set; }
}

public class WidgetHistoryItem
{
    public string Role { get; set; } = "user";
    public string Content { get; set; } = "";
}

public class ToolResult
{
    public string Text { get; set; } = "";
    public List<object>? Products { get; set; }
}

public class ChatProductDto
{
    public int ProductID { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public decimal Price { get; set; }
    public string? ImageUrl { get; set; }
    public int VariantID { get; set; }
    public int Stock { get; set; }
    public string? AttrsDesc { get; set; }
    public string Url { get; set; } = "";
}