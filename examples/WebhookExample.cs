// ASP.NET Core Minimal API signed webhook receiver example for Varizbin
// Store processed event_id values in your database in production.
using System.Collections.Concurrent;
using System.Text.Json;
using Varizbin.Sdk;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var apiSecret = Environment.GetEnvironmentVariable("VARIZBIN_API_SECRET")
    ?? throw new InvalidOperationException("Set VARIZBIN_API_SECRET");
var client = new VarizbinClient(VarizbinClient.DefaultBaseUrl, "", apiSecret);
var seenEvents = new ConcurrentDictionary<string, bool>();

app.MapPost("/varizbin/webhook", async (HttpRequest req) =>
{
    using var reader = new StreamReader(req.Body);
    var rawBody = await reader.ReadToEndAsync();
    var headers = req.Headers.ToDictionary(h => h.Key, h => h.Value.ToString());

    if (!client.VerifyWebhook(rawBody, headers))
        return Results.Unauthorized();

    using var doc = JsonDocument.Parse(rawBody);
    var root = doc.RootElement;
    var evt = root.GetProperty("event").GetString();
    var eventId = root.GetProperty("event_id").GetString() ?? "";

    if (!string.IsNullOrEmpty(eventId) && !seenEvents.TryAdd(eventId, true))
        return Results.Ok(new { ok = true, duplicate = true });

    if (evt == "order.paid")
    {
        var order = root.GetProperty("order");
        var deliveredOnce = order.TryGetProperty("delivered_once", out var d) && d.GetBoolean();
        if (deliveredOnce)
        {
            Console.WriteLine($"PAID order={order.GetProperty("id").GetString()}");
            // Deliver the product exactly once here
        }
    }
    return Results.Ok(new { ok = true });
});

app.Run();
