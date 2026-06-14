// ================================================================
//  BotPollingService.cs — фоновий сервіс polling
// ================================================================

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace ToxicBot;

public class BotPollingService : BackgroundService
{
    private readonly ITelegramBotClient _bot;
    private readonly IServiceProvider _services;
    private readonly ILogger<BotPollingService> _logger;

    public BotPollingService(
        ITelegramBotClient bot,
        IServiceProvider services,
        ILogger<BotPollingService> logger)
    {
        _bot = bot;
        _services = services;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var me = await _bot.GetMe(stoppingToken);
        _logger.LogInformation("Бот запущено: @{Username}", me.Username);

        var options = new ReceiverOptions
        {
            AllowedUpdates = [UpdateType.Message, UpdateType.CallbackQuery]
        };

        await _bot.ReceiveAsync(
            updateHandler: HandleUpdateAsync,
            errorHandler: HandleErrorAsync,
            receiverOptions: options,
            cancellationToken: stoppingToken);
    }

    private async Task HandleUpdateAsync(
        ITelegramBotClient bot,
        Update update,
        CancellationToken ct)
    {
        try
        {
            using var scope = _services.CreateScope();
            var handler = scope.ServiceProvider.GetRequiredService<Services.BotHandlerService>();
            await handler.HandleAsync(update, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Помилка обробки update");
        }
    }

    private Task HandleErrorAsync(
    ITelegramBotClient bot,
    Exception exception,
    CancellationToken ct)
    {
        _logger.LogError(exception, "Telegram polling помилка");
        return Task.CompletedTask;
    }
}