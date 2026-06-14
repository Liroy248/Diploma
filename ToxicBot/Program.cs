// ================================================================
//  ToxicBot — Program.cs
//  Telegram бот для ToXic Shop
// ================================================================

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using ToxicBot;
using ToxicBot.Services;

var host = Host.CreateDefaultBuilder(args)
    .ConfigureServices((ctx, services) =>
    {
        var config = ctx.Configuration;

        // Telegram Bot
        services.AddSingleton<ITelegramBotClient>(sp =>
            new TelegramBotClient(config["Telegram:BotToken"]
                ?? throw new InvalidOperationException("Telegram:BotToken не вказано")));

        // HTTP клієнт для Shop API
        services.AddHttpClient<ShopApiService>(client =>
        {
            client.BaseAddress = new Uri(config["ShopApi:BaseUrl"]
                ?? "https://localhost:7097/");
        });

        // HTTP клієнт для AI API
        services.AddHttpClient<AiBotService>(client =>
        {
            client.BaseAddress = new Uri(config["AiApi:BaseUrl"]
                ?? "https://localhost:7002/");
        });

        // Сервіси
        services.AddSingleton<SessionStore>();
        services.AddScoped<BotHandlerService>();

        // Polling
        services.AddHostedService<BotPollingService>();
    })
    .ConfigureLogging(logging =>
    {
        logging.SetMinimumLevel(LogLevel.Information);
    })
    .Build();

await host.RunAsync();