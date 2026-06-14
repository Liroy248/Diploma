namespace Shop.Data.DTO
{
    // DTO для ответа Telegram API
    public record TelegramChatMemberResponse(TelegramChatMemberResult? Result);
    public record TelegramChatMemberResult(string? Status);
}
