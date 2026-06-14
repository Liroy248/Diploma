// ================================================================
//  BotController.cs — ендпоінти Shop для Telegram бота
//  Додати в основний проект Shop
// ================================================================

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.Data;
using System.Security.Claims;
using System.Security.Cryptography;

namespace Shop.Controllers;

[AllowAnonymous]
public class BotController : Controller
{
    private readonly eComerceDbContext _db;
    private readonly IConfiguration _config;

    public BotController(eComerceDbContext db, IConfiguration config)
    {
        _db = db;
        _config = config;
    }

    private bool ValidateBotSecret() =>
        Request.Headers.TryGetValue("X-Bot-Secret", out var secret) &&
        secret == _config["ShopApi:BotSecret"];

    // ── GET /Bot/VerifyToken ─────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> VerifyToken(string token)
    {
        if (!ValidateBotSecret()) return Unauthorized();

        var record = await _db.BotAuthTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t =>
                t.Token == token &&
                t.ExpiresAt > DateTime.Now &&
                !t.IsUsed);

        if (record == null) return NotFound();

        record.IsUsed = true;
        await _db.SaveChangesAsync();

        return Json(new
        {
            userID = record.User.UserID,
            firstName = record.User.FirstName,
            lastName = record.User.LastName,
            email = record.User.Email,
            phone = record.User.PhoneNumber
        });
    }

    // ── GET /Bot/SearchProducts ──────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> SearchProducts(string? q, int max = 5)
    {
        if (!ValidateBotSecret()) return Unauthorized();

        var query = _db.Products
            .Include(p => p.Category)
            .Include(p => p.ProductVariants)
                .ThenInclude(v => v.ProductImages)
            .Where(p => p.Category.IsActive == true)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(p =>
                p.Name.Contains(q) ||
                (p.TechnicalDescription != null && p.TechnicalDescription.Contains(q)) ||
                p.Category.Name.Contains(q));

        var products = await query.Take(max).ToListAsync();

        var baseUrl = $"{Request.Scheme}://{Request.Host}";

        return Json(products.Select(p =>
        {
            var v = p.ProductVariants.FirstOrDefault();
            var image = v?.ProductImages
                .OrderByDescending(i => i.IsPrimary == true)
                .Select(i => "/photos/" + i.ImageURL)
                .FirstOrDefault();
            return new
            {
                productID = p.ProductID,
                name = p.Name,
                category = p.Category?.Name ?? "",
                price = v?.Price ?? 0,
                imageUrl = image,
                stock = v?.StockQuantity ?? 0,
                url = $"{baseUrl}/Shop/Product/{p.ProductID}"
            };
        }));
    }

    // ── GET /Bot/Categories ──────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> Categories()
    {
        if (!ValidateBotSecret()) return Unauthorized();

        var cats = await _db.Categories
            .Where(c => c.IsActive == true && c.ParentCategoryID == null)
            .OrderBy(c => c.Name)
            .Select(c => new
            {
                categoryID = c.CategoryID,
                name = c.Name,
                slug = c.Slug ?? c.CategoryID.ToString()
            })
            .ToListAsync();

        return Json(cats);
    }

    // ── GET /Bot/MyPets ──────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> MyPets(int userId)
    {
        if (!ValidateBotSecret()) return Unauthorized();

        var pets = await _db.Pets
            .Where(p => p.UserID == userId && p.IsActive)
            .Select(p => new
            {
                petID = p.PetID,
                name = p.Name,
                species = p.Species,
                breed = p.Breed,
                weightKg = p.WeightKg,
                notes = p.Notes,
                notesAiSummary = p.NotesAiSummary
            })
            .ToListAsync();

        return Json(pets);
    }

    // ── GET /Bot/MyOrders ────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> MyOrders(int userId)
    {
        if (!ValidateBotSecret()) return Unauthorized();

        var orders = await _db.Orders
            .Where(o => o.UserID == userId)
            .OrderByDescending(o => o.CreatedAt)
            .Take(10)
            .Select(o => new
            {
                orderID = o.OrderID,
                orderNumber = o.OrderNumber,
                status = o.Status,
                total = o.Total,
                createdAt = o.CreatedAt
            })
            .ToListAsync();

        return Json(orders);
    }

    // ── POST /Bot/LinkTelegram ───────────────────────────────────
    [HttpPost]
    public async Task<IActionResult> LinkTelegram([FromBody] LinkTelegramRequest req)
    {
        if (!ValidateBotSecret()) return Unauthorized();

        var user = await _db.Users.FindAsync(req.UserId);
        if (user == null) return NotFound();

        user.TelegramChatId = req.TelegramChatId;
        user.TelegramUsername = req.TelegramUsername;
        await _db.SaveChangesAsync();

        return Ok();
    }

    // ── GET /Bot/TelegramLogin ───────────────────────────────────
    // Сторінка яка генерує токен і редіректить в бот або на логін
    public async Task<IActionResult> TelegramLogin(long chatId)
    {
        var isAuth = User.Identity?.IsAuthenticated ?? false;

        if (!isAuth)
        {
            // Зберігаємо chatId в сесії і редіректимо на логін
            HttpContext.Session.SetString("tg_chat_id", chatId.ToString());
            return Redirect($"/Auth/Login?returnUrl={Uri.EscapeDataString($"/Bot/TelegramCallback")}");
        }

        return await GenerateBotTokenAndRedirect(chatId);
    }

    // ── GET /Bot/TelegramCallback ────────────────────────────────
    // Викликається після логіну
    [Authorize]
    public async Task<IActionResult> TelegramCallback()
    {
        var chatIdStr = HttpContext.Session.GetString("tg_chat_id");
        if (!long.TryParse(chatIdStr, out var chatId))
            return BadRequest("Немає chatId в сесії");

        HttpContext.Session.Remove("tg_chat_id");
        return await GenerateBotTokenAndRedirect(chatId);
    }

    private async Task<IActionResult> GenerateBotTokenAndRedirect(long chatId)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId))
            return Unauthorized();

        // Генеруємо токен
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace("+", "-").Replace("/", "_").Replace("=", "");

        _db.BotAuthTokens.Add(new Data.Models.BotAuthToken
        {
            UserID = userId,
            Token = token,
            ExpiresAt = DateTime.Now.AddMinutes(5),
            IsUsed = false,
            CreatedAt = DateTime.Now
        });
        await _db.SaveChangesAsync();

        var botUsername = _config["Telegram:BotUsername"] ?? "your_bot";
        var deepLink = $"https://t.me/{botUsername}?start={token}";

        // Сторінка з редіректом
        return Content($"""
            <!DOCTYPE html>
            <html>
            <head>
                <meta charset="utf-8">
                <title>Перехід в Telegram</title>
                <meta http-equiv="refresh" content="2;url={deepLink}">
            </head>
            <body style="font-family:sans-serif;text-align:center;padding:40px">
                <h2>✅ Авторизація успішна!</h2>
                <p>Переходимо в Telegram бот...</p>
                <a href="{deepLink}">Натисніть якщо не перекинуло автоматично</a>
            </body>
            </html>
            """, "text/html");
    }

    // ── DTOs ─────────────────────────────────────────────────────
    public record LinkTelegramRequest(
        int UserId,
        long TelegramChatId,
        string? TelegramUsername);
}