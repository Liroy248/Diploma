// ══════════════════════════════════════════════════════════════════
//  Services/SmsService.cs  (ЗАГЛУШКА)
// ══════════════════════════════════════════════════════════════════
//namespace Shop.Services;

public interface ISmsService
{
    Task<bool> SendCodeAsync(string phoneNumber, string code);
}

/// <summary>
/// Заглушка SMS. Код пишется в лог и возвращается через LastSentCode
/// для отображения на странице при разработке.
/// Замени реализацию на реальный провайдер (SMSC, Twilio и т.д.).
/// </summary>
public class StubSmsService : ISmsService
{
    private readonly ILogger<StubSmsService> _logger;

    public string? LastSentCode { get; private set; }
    public string? LastSentPhone { get; private set; }

    public StubSmsService(ILogger<StubSmsService> logger)
    {
        _logger = logger;
    }

    public Task<bool> SendCodeAsync(string phoneNumber, string code)
    {
        LastSentCode = code;
        LastSentPhone = phoneNumber;
        _logger.LogWarning("[SMS STUB] Phone: {Phone} | Code: {Code}", phoneNumber, code);
        return Task.FromResult(true);
    }
}