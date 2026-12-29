// Telegram.Bot integration reference for Varizbin C# / .NET SDK.
//
// In your bot project:
//   dotnet add package Telegram.Bot
//   Add reference to src/Varizbin.Sdk/Varizbin.Sdk.csproj
//
// Environment variables (see .env.example):
//   BOT_TOKEN, VARIZBIN_API_KEY, VARIZBIN_API_SECRET, VARIZBIN_BASE_URL

/*
using System.Text.Json;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Varizbin.Sdk;

var bot = new TelegramBotClient(Environment.GetEnvironmentVariable("BOT_TOKEN")!);
using var varizbin = new VarizbinClient(
    Environment.GetEnvironmentVariable("VARIZBIN_BASE_URL") ?? "https://varizbin.ir",
    Environment.GetEnvironmentVariable("VARIZBIN_API_KEY")!,
    Environment.GetEnvironmentVariable("VARIZBIN_API_SECRET")!
);

using var cts = new CancellationTokenSource();
bot.StartReceiving(
    async (client, update, ct) =>
    {
        if (update.Message?.Text == "/buy" && update.Message.From is not null)
        {
            var orderId = $"inv-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}-{update.Message.From.Id}";
            var res = await varizbin.CreateOrderAsync(new CreateOrderRequest
            {
                OrderId = orderId,
                AmountToman = 150000,
                CustomerRef = $"tg:{update.Message.From.Id}",
                Description = "Order from Telegram.Bot",
            }, ct);

            var amount = res.Data.GetProperty("payable_amount_toman").GetInt64();
            var payUrl = res.Data.GetProperty("payment_url").GetString();
            await client.SendMessage(
                update.Message.Chat.Id,
                $"Order #{orderId}\nPayable: {amount:N0} Toman\nLink: {payUrl}",
                cancellationToken: ct
            );
        }
    },
    (client, ex, ct) => Task.CompletedTask,
    new ReceiverOptions(),
    cts.Token
);

Console.ReadLine();
*/
