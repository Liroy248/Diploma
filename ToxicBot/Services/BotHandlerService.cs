// ================================================================
//  BotHandlerService.cs — обробка повідомлень
// ================================================================

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace ToxicBot.Services;

public class BotHandlerService
{
    private readonly ITelegramBotClient _bot;
    private readonly SessionStore _sessions;
    private readonly ShopApiService _shop;
    private readonly AiBotService _ai;
    private readonly IConfiguration _config;
    private readonly ILogger<BotHandlerService> _logger;

    private string ShopBaseUrl => _config["ShopApi:BaseUrl"]?.TrimEnd('/') ?? "https://localhost:7097";

    public BotHandlerService(
        ITelegramBotClient bot,
        SessionStore sessions,
        ShopApiService shop,
        AiBotService ai,
        IConfiguration config,
        ILogger<BotHandlerService> logger)
    {
        _bot = bot;
        _sessions = sessions;
        _shop = shop;
        _ai = ai;
        _config = config;
        _logger = logger;
    }

    public async Task HandleAsync(Update update, CancellationToken ct)
    {
        if (update.Message is { } msg)
            await HandleMessageAsync(msg, ct);
        else if (update.CallbackQuery is { } cb)
            await HandleCallbackAsync(cb, ct);
    }

    // ── Повідомлення ─────────────────────────────────────────────
    private async Task HandleMessageAsync(Message msg, CancellationToken ct)
    {
        if (msg.Text is not { } text) return;

        var chatId = msg.Chat.Id;
        var session = _sessions.GetOrCreate(chatId);
        var lower = text.ToLower().Trim();

        _logger.LogInformation("[{ChatId}] {Text}", chatId, text);

        // /start з токеном
        if (text.StartsWith("/start"))
        {
            var parts = text.Split(' ', 2);
            if (parts.Length == 2 && !string.IsNullOrWhiteSpace(parts[1]))
                await HandleStartWithToken(session, parts[1], msg, ct);
            else
                await SendWelcome(session, msg, ct);
            return;
        }

        // Команди і ключові слова авторизації — перехоплюємо ДО AI
        if (lower is "/login" or "🔐 увійти" or "/logout" or "🚪 вийти" ||
            lower.Contains("авторизу") || lower.Contains("увійти") ||
            lower.Contains("войти") || lower.Contains("авторизоваться") ||
            lower.Contains("ссылку для авторизации") || lower.Contains("посилання для авторизації"))
        {
            if (lower is "/logout" or "🚪 вийти")
                await HandleLogout(session, chatId, ct);
            else
                await SendLoginLink(session, chatId, ct);
            return;
        }

        switch (lower)
        {
            case "/help":
                await SendHelp(chatId, ct);
                return;
            case "/myorders" or "📦 мої замовлення":
                await SendMyOrders(session, chatId, ct);
                return;
            case "/mypets" or "🐾 мої улюбленці":
                await SendMyPets(session, chatId, ct);
                return;
            case "/catalog" or "🛍 каталог":
                await SendCatalog(chatId, ct);
                return;
        }

        // Все остальное — в AI
        await HandleAiMessage(session, text, chatId, ct);
    }

    // ── /start з токеном ─────────────────────────────────────────
    private async Task HandleStartWithToken(
        ChatSession session, string token, Message msg, CancellationToken ct)
    {
        var user = await _shop.VerifyTokenAsync(token);
        if (user == null)
        {
            await _bot.SendMessage(msg.Chat.Id,
                "❌ Посилання недійсне або застаріло. Спробуйте ще раз.",
                cancellationToken: ct);
            return;
        }

        // Прив'язуємо Telegram до акаунту
        await _shop.LinkTelegramAsync(user.UserID, msg.Chat.Id, msg.From?.Username);

        session.UserID = user.UserID;
        session.FirstName = user.FirstName;
        session.UserName = msg.From?.Username;
        _sessions.Set(msg.Chat.Id, session);

        var name = user.FirstName ?? "друже";
        await _bot.SendMessage(msg.Chat.Id,
            $"✅ Вітаємо, *{EscapeMd(name)}*\\! Ви успішно увійшли в ToXic Shop\\.\n\n" +
            "Тепер я знаю ваших улюбленців і можу показувати ваші замовлення 🐾",
            parseMode: ParseMode.MarkdownV2,
            replyMarkup: BuildMainKeyboard(true),
            cancellationToken: ct);
    }

    // ── Welcome ──────────────────────────────────────────────────
    private async Task SendWelcome(ChatSession session, Message msg, CancellationToken ct)
    {
        var chatId = msg.Chat.Id;
        var isAuth = session.IsAuth;
        var name = session.FirstName ?? msg.From?.FirstName ?? "";

        var greeting = isAuth
            ? $"З поверненням, *{EscapeMd(name)}*\\! 👋"
            : "Привіт\\! 👋 Я помічник *ToXic Shop* \\— магазину товарів для домашніх тварин\\.";

        var text = $"{greeting}\n\n" +
            "Я можу:\n" +
            "🔍 Шукати товари\n" +
            "🐾 Підбирати товари для вашого улюбленця\n" +
            "📦 Показувати ваші замовлення\n\n" +
            "Просто напишіть що шукаєте\\!";

        await _bot.SendMessage(chatId, text,
            parseMode: ParseMode.MarkdownV2,
            replyMarkup: BuildMainKeyboard(isAuth),
            cancellationToken: ct);
    }

    // ── AI повідомлення ──────────────────────────────────────────
    private async Task HandleAiMessage(
        ChatSession session, string text, long chatId, CancellationToken ct)
    {
        // Показуємо "печатає..."
        await _bot.SendChatAction(chatId, ChatAction.Typing, cancellationToken: ct);

        var systemPrompt = BuildSystemPrompt(session);

        // Перший виклик
        var response = await _ai.SendAsync(text, session.History, systemPrompt);

        if (!response.Success)
        {
            await _bot.SendMessage(chatId,
                "😔 Виникла помилка. Спробуйте ще раз.",
                cancellationToken: ct);
            return;
        }

        string finalText;
        List<BotProductDto>? products = null;

        // Tool calling
        if (response.Type == "command" && response.Command != null)
        {
            await _bot.SendChatAction(chatId, ChatAction.Typing, cancellationToken: ct);
            var toolResult = await ExecuteTool(response.Command, session);

            // Другий виклик з результатами
            var toolContext = $"Результат інструменту '{response.Command.Action}':\n{toolResult.Text}\n\n" +
                "Дай коротку корисну відповідь українською. ЗАВЖДИ відповідай в JSON: {{\"type\":\"answer\",\"text\":\"...\"}}";

            var history2 = new List<SessionMessage>(session.History)
            {
                new("assistant", response.Text)
            };
            var response2 = await _ai.SendAsync(toolContext, history2, systemPrompt);
            finalText = response2.Success ? response2.Text : response.Text;
            products = toolResult.Products;
        }
        else
        {
            finalText = response.Text;
        }

        // Зберігаємо в історію
        session.History.Add(new SessionMessage("user", text));
        session.History.Add(new SessionMessage("assistant", finalText));
        if (session.History.Count > 40)
            session.History = session.History.TakeLast(40).ToList();
        _sessions.Set(chatId, session);

        // Відправляємо відповідь
        await SendAiResponse(chatId, finalText, products, ct);
    }

    private async Task SendAiResponse(
        long chatId, string text, List<BotProductDto>? products, CancellationToken ct)
    {
        // Текст відповіді
        var safeText = EscapeMd(text);
        await _bot.SendMessage(chatId, safeText,
            parseMode: ParseMode.MarkdownV2,
            cancellationToken: ct);

        // Картки товарів
        if (products?.Any() == true)
        {
            foreach (var p in products.Take(5))
            {
                var productText = $"🛍 *{EscapeMd(p.Name)}*\n" +
                    $"Категорія: {EscapeMd(p.Category)}\n" +
                    $"Ціна: *{p.Price:N0} ₴*\n" +
                    (p.Stock > 0 ? "✅ В наявності" : "❌ Немає в наявності");

                var keyboard = new InlineKeyboardMarkup(
                    InlineKeyboardButton.WithUrl(
                        "🔗 Переглянути товар",
                        $"{ShopBaseUrl}/Shop/Product/{p.ProductID}"));

                if (p.ImageUrl != null)
                {
                    try
                    {
                        await _bot.SendPhoto(chatId,
                            InputFile.FromUri(new Uri($"{ShopBaseUrl}{p.ImageUrl}")),
                            caption: productText,
                            parseMode: ParseMode.MarkdownV2,
                            replyMarkup: keyboard,
                            cancellationToken: ct);
                        continue;
                    }
                    catch { /* якщо фото не вдалося — відправимо текст */ }
                }

                await _bot.SendMessage(chatId, productText,
                    parseMode: ParseMode.MarkdownV2,
                    replyMarkup: keyboard,
                    cancellationToken: ct);
            }
        }
    }

    // ── Tool calling ─────────────────────────────────────────────
    private async Task<(string Text, List<BotProductDto>? Products)> ExecuteTool(
        AiBotCommand cmd, ChatSession session)
    {
        switch (cmd.Action)
        {
            case "search_products":
                {
                    var query = cmd.Params.GetValueOrDefault("query") ?? "";
                    var products = await _shop.SearchProductsAsync(query);
                    if (!products.Any())
                        return ("Товарів не знайдено.", null);
                    var summary = $"Знайдено {products.Count}: " +
                        string.Join(", ", products.Select(p => $"{p.Name} ({p.Price:N0} ₴)"));
                    return (summary, products);
                }

            case "get_categories":
                {
                    var cats = await _shop.GetCategoriesAsync();
                    var text = "Категорії: " + string.Join(", ", cats.Select(c => c.Name));
                    return (text, null);
                }

            case "get_pet_info":
                {
                    if (!session.IsAuth)
                        return ("Користувач не авторизований.", null);
                    var pets = await _shop.GetPetsAsync(session.UserID!.Value);
                    if (!pets.Any())
                        return ("У користувача немає улюбленців.", null);
                    var text = "Улюбленці: " + string.Join("; ", pets.Select(p =>
                        $"{p.Name} ({p.Species}{(p.Breed != null ? ", " + p.Breed : "")})"));
                    return (text, null);
                }

            default:
                return ("Невідомий інструмент.", null);
        }
    }

    // ── Мої замовлення ───────────────────────────────────────────
    private async Task SendMyOrders(ChatSession session, long chatId, CancellationToken ct)
    {
        if (!session.IsAuth)
        {
            await SendLoginRequired(chatId, ct);
            return;
        }

        var orders = await _shop.GetOrdersAsync(session.UserID!.Value);
        if (!orders.Any())
        {
            await _bot.SendMessage(chatId, "📦 Замовлень поки немає\\.",
                parseMode: ParseMode.MarkdownV2, cancellationToken: ct);
            return;
        }

        var text = "📦 *Ваші замовлення:*\n\n" +
            string.Join("\n", orders.Take(10).Select(o =>
                $"\\#{EscapeMd(o.OrderNumber)} — {EscapeMd(StatusLabel(o.Status))} — *{o.Total:N0} ₴*\n" +
                $"_{o.CreatedAt:dd\\.MM\\.yyyy}_"));

        await _bot.SendMessage(chatId, text,
            parseMode: ParseMode.MarkdownV2, cancellationToken: ct);
    }

    // ── Мої улюбленці ────────────────────────────────────────────
    private async Task SendMyPets(ChatSession session, long chatId, CancellationToken ct)
    {
        if (!session.IsAuth)
        {
            await SendLoginRequired(chatId, ct);
            return;
        }

        var pets = await _shop.GetPetsAsync(session.UserID!.Value);
        if (!pets.Any())
        {
            await _bot.SendMessage(chatId,
                "🐾 У вас немає зареєстрованих улюбленців\\.\n" +
                $"[Додати улюбленця]({EscapeMd(ShopBaseUrl)}/Account)",
                parseMode: ParseMode.MarkdownV2, cancellationToken: ct);
            return;
        }

        var text = "🐾 *Ваші улюбленці:*\n\n" +
            string.Join("\n\n", pets.Select(p =>
                $"*{EscapeMd(p.Name)}* \\— {EscapeMd(p.Species)}" +
                (p.Breed != null ? $", {EscapeMd(p.Breed)}" : "") +
                (p.WeightKg != null ? $"\nВага: {p.WeightKg} кг" : "") +
                (p.NotesAiSummary != null ? $"\n_{EscapeMd(p.NotesAiSummary)}_" : "")));

        await _bot.SendMessage(chatId, text,
            parseMode: ParseMode.MarkdownV2, cancellationToken: ct);
    }

    // ── Каталог ──────────────────────────────────────────────────
    private async Task SendCatalog(long chatId, CancellationToken ct)
    {
        var cats = await _shop.GetCategoriesAsync();
        if (!cats.Any())
        {
            await _bot.SendMessage(chatId, "Каталог порожній.", cancellationToken: ct);
            return;
        }

        var buttons = cats.Select(c =>
            new[] { InlineKeyboardButton.WithUrl(c.Name,
                $"{ShopBaseUrl}/Shop/Category/{c.Slug}") }).ToArray();

        await _bot.SendMessage(chatId, "🛍 *Категорії товарів:*",
            parseMode: ParseMode.MarkdownV2,
            replyMarkup: new InlineKeyboardMarkup(buttons),
            cancellationToken: ct);
    }

    // ── Посилання для входу ──────────────────────────────────────
    private async Task SendLoginLink(ChatSession session, long chatId, CancellationToken ct)
    {
        if (session.IsAuth)
        {
            await _bot.SendMessage(chatId,
                $"✅ Ви вже авторизовані як {session.FirstName ?? "користувач"}",
                cancellationToken: ct);
            return;
        }

        var loginUrl = $"{ShopBaseUrl}/Bot/TelegramLogin?chatId={chatId}";

        await _bot.SendMessage(chatId,
    $"🔐 Авторизація\n\n" +
    $"Скопіюйте посилання та відкрийте у браузері:\n\n" +
    $"<code>{loginUrl}</code>\n\n" +
    $"Після входу на сайті бот автоматично вас розпізнає.",
    parseMode: ParseMode.Html,
    cancellationToken: ct);
    }

    // ── Вийти ────────────────────────────────────────────────────
    private async Task HandleLogout(ChatSession session, long chatId, CancellationToken ct)
    {
        session.UserID = null;
        session.FirstName = null;
        session.History.Clear();
        _sessions.Set(chatId, session);

        await _bot.SendMessage(chatId, "👋 Ви вийшли з акаунту\\.",
            parseMode: ParseMode.MarkdownV2,
            replyMarkup: BuildMainKeyboard(false),
            cancellationToken: ct);
    }

    // ── Callback (inline кнопки) ─────────────────────────────────
    private async Task HandleCallbackAsync(CallbackQuery cb, CancellationToken ct)
    {
        await _bot.AnswerCallbackQuery(cb.Id, cancellationToken: ct);
    }

    // ── Helpers ──────────────────────────────────────────────────
    private async Task SendLoginRequired(long chatId, CancellationToken ct)
    {
        var loginUrl = $"{ShopBaseUrl}/Bot/TelegramLogin?chatId={chatId}";
        var keyboard = new InlineKeyboardMarkup(
            InlineKeyboardButton.WithUrl("🔐 Увійти через сайт", loginUrl));

        await _bot.SendMessage(chatId,
            "🔐 Для цього потрібно увійти в акаунт:",
            replyMarkup: keyboard, cancellationToken: ct);
    }

    private async Task SendHelp(long chatId, CancellationToken ct)
    {
        var text = "*ToXic Shop Bot* \\— помічник магазину для тварин\n\n" +
            "Команди:\n" +
            "/start \\— головне меню\n" +
            "/catalog \\— каталог товарів\n" +
            "/myorders \\— мої замовлення\n" +
            "/mypets \\— мої улюбленці\n" +
            "/login \\— увійти в акаунт\n" +
            "/logout \\— вийти\n\n" +
            "Або просто напишіть що шукаєте \\— я знайду\\!";

        await _bot.SendMessage(chatId, text,
            parseMode: ParseMode.MarkdownV2, cancellationToken: ct);
    }

    private ReplyKeyboardMarkup BuildMainKeyboard(bool isAuth)
    {
        var rows = new List<KeyboardButton[]>
        {
            new[] { new KeyboardButton("🔍 Пошук товарів"), new KeyboardButton("🛍 Каталог") }
        };

        if (isAuth)
            rows.Add(new[] { new KeyboardButton("📦 Мої замовлення"), new KeyboardButton("🐾 Мої улюбленці") });
        else
            rows.Add(new[] { new KeyboardButton("🔐 Увійти") });

        return new ReplyKeyboardMarkup(rows) { ResizeKeyboard = true };
    }

    private string BuildSystemPrompt(ChatSession session)
    {
        var auth = session.IsAuth
            ? $"Користувач авторизований: {session.FirstName}."
            : "Користувач не авторизований.";

        return $@"
        Ти — AI-помічник Telegram бота магазину ToXic Shop (товари для домашніх тварин).
        {auth}
        Відповідай ТІЛЬКИ українською мовою. Будь коротким і конкретним — це Telegram.
        
        ВАЖЛИВО: Ти НЕ можеш авторизувати користувачів, приймати паролі або телефони.
        Якщо користувач хоче авторизуватися — скажи йому написати /login.
        Ти НЕ маєш доступу до акаунтів, паролів або особистих даних напряму.
        
        ЗАВЖДИ відповідай в JSON:
        {{""type"":""answer"",""text"":""відповідь""}}
        
        Доступні інструменти: search_products, get_categories, get_pet_info
        ";
    }

    private static string StatusLabel(string status) => status switch
    {
        "new" => "Новий",
        "confirmed" => "Підтверджено",
        "shipped" => "Відправлено",
        "delivered" => "Доставлено",
        "cancelled" => "Скасовано",
        _ => status
    };

    // Екранування для MarkdownV2
    private static string EscapeMd(string text) =>
        text.Replace("_", "\\_").Replace("*", "\\*").Replace("[", "\\[")
            .Replace("]", "\\]").Replace("(", "\\(").Replace(")", "\\)")
            .Replace("~", "\\~").Replace("`", "\\`").Replace(">", "\\>")
            .Replace("#", "\\#").Replace("+", "\\+").Replace("-", "\\-")
            .Replace("=", "\\=").Replace("|", "\\|").Replace("{", "\\{")
            .Replace("}", "\\}").Replace(".", "\\.").Replace("!", "\\!");
}