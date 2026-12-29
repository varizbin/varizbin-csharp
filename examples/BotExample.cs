// Minimal Long-Polling example for Telegram/Bale bots in C# (.NET 8+)
using Varizbin.Sdk;

var apiKey = Environment.GetEnvironmentVariable("VARIZBIN_API_KEY") ?? "";
var apiSecret = Environment.GetEnvironmentVariable("VARIZBIN_API_SECRET") ?? "";
if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(apiSecret))
{
    Console.Error.WriteLine("Set VARIZBIN_API_KEY and VARIZBIN_API_SECRET");
    return 1;
}

using var client = new VarizbinClient(VarizbinClient.DefaultBaseUrl, apiKey, apiSecret);
var created = await client.CreateOrderAsync(new CreateOrderRequest
{
    OrderId = $"inv-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}",
    AmountToman = 150000,
    CustomerRef = "tg:123456789",
    Description = "Sample C# bot order",
});

if (!created.Ok || created.Data is null)
{
    Console.Error.WriteLine($"API error ({created.HttpStatus}): {created.Error?.Message}");
    return 1;
}

var data = created.Data.Value;
var orderId = data.GetProperty("id").GetString() ?? "";
var payable = data.GetProperty("payable_amount_toman").GetInt64();
var payUrl = data.TryGetProperty("payment_url", out var pu) ? pu.GetString() : "";
Console.WriteLine($"Created {orderId} | Pay {payable:N0} Toman | {payUrl}");

for (int i = 0; i < 60; i++)
{
    await Task.Delay(TimeSpan.FromSeconds(5));
    var st = await client.GetOrderAsync(orderId);
    if (!st.Ok || st.Data is null) continue;
    var status = st.Data.Value.GetProperty("status").GetString();
    var deliveredOnce = st.Data.Value.TryGetProperty("delivered_once", out var d) && d.GetBoolean();
    Console.WriteLine($"Status: {status}");
    if (status == "paid" && deliveredOnce)
    {
        Console.WriteLine("Payment confirmed! Deliver product once.");
        return 0;
    }
    if (status is "expired" or "rejected" or "canceled")
    {
        Console.WriteLine($"Order ended with status: {status}");
        return 0;
    }
}
return 0;
