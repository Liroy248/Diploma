// ══════════════════════════════════════════════════════════════════
//  Services/TelegramAuthService.cs
// ══════════════════════════════════════════════════════════════════
//using Shop.Services.Shop.Services;
using Shop.Data.DTO;
using System.Net.Http.Json;

namespace Shop.Services;

public class TelegramAuthService
{
    private readonly IConfiguration _config;
    private readonly ILogger<TelegramAuthService> _logger;
    private readonly HttpClient _http;
    private readonly ISmsService _sms;

    public TelegramAuthService(
        IConfiguration config,
        ILogger<TelegramAuthService> logger,
        IHttpClientFactory httpFactory,
        ISmsService sms)
    {
        _config = config;
        _logger = logger;
        _http = httpFactory.CreateClient("Telegram");
        _sms = sms;
    }

    /// <summary>
    /// Пытается отправить код через Telegram.
    /// Если chatId есть — шлёт туда, иначе fallback на SMS.
    /// Возвращает канал: "telegram" или "sms"
    /// </summary>
    public async Task<string> SendCodeAsync(long? telegramChatId, string? phoneNumber, string code)
    {
        if (telegramChatId.HasValue)
        {
            var sent = await TrySendTelegramAsync(telegramChatId.Value, code);
            if (sent) return "telegram";
        }

        // Fallback на SMS
        if (!string.IsNullOrEmpty(phoneNumber))
        {
            await _sms.SendCodeAsync(phoneNumber, code);
            return "sms";
        }

        _logger.LogError("No channel available for 2FA code delivery");
        throw new InvalidOperationException("Нет доступного канала для отправки кода");
    }

    private async Task<bool> TrySendTelegramAsync(long chatId, string code)
    {
        try
        {
            var token = _config["Telegram:BotToken"]
                ?? throw new InvalidOperationException("Telegram:BotToken not configured");

            var url = $"https://api.telegram.org/bot{token}/sendMessage";
            var payload = new
            {
                chat_id = chatId,
                text = $"🔐 Ваш код подтверждения ToXic Shop: *{code}*\n\nКод действителен 5 минут.",
                parse_mode = "Markdown"
            };

            var response = await _http.PostAsJsonAsync(url, payload);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Telegram send failed for chatId {ChatId}", chatId);
            return false;
        }
    }

    /// <summary>
    /// Проверяет, подписан ли пользователь на канал
    /// </summary>
    public async Task<bool> IsSubscribedAsync(long chatId)
    {
        try
        {
            var token = _config["Telegram:BotToken"]!;
            var channelId = _config["Telegram:ChannelId"]!; // например @toxic_shop
            var url = $"https://api.telegram.org/bot{token}/getChatMember?chat_id={channelId}&user_id={chatId}";

            var response = await _http.GetFromJsonAsync<TelegramChatMemberResponse>(url);
            var status = response?.Result?.Status;
            return status is "member" or "administrator" or "creator";
        }
        catch
        {
            return false;
        }
    }
}