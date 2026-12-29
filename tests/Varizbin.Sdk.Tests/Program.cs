using System.Net;
using System.Security.Cryptography;
using System.Text;
using Varizbin.Sdk;

int passed = 0;
int failed = 0;

void Assert(bool cond, string name)
{
    if (cond)
    {
        Console.WriteLine($"[PASS] {name}");
        passed++;
    }
    else
    {
        Console.WriteLine($"[FAIL] {name}");
        failed++;
    }
}

// 1. Canonical HMAC-SHA256 signing
using (var c = new VarizbinClient("https://varizbin.ir/", "pk_test_123", "sk_test_secret"))
{
    var body = """{"order_id":"inv-1","amount_toman":150000}""";
    var ts = "1798268400";
    var nonce = "abcdef1234567890abcdef12";
    var got = c.Sign("post", "/api/v1/orders", ts, nonce, body);
    using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes("sk_test_secret"));
    var want = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes($"POST\n/api/v1/orders\n{ts}\n{nonce}\n{body}"))).ToLowerInvariant();
    Assert(got == want, "Sign computes canonical HMAC-SHA256 hex");
}

// 2. Endpoint calls + headers via mock HttpMessageHandler
var handler = new RecordingHandler();
using (var http = new HttpClient(handler))
using (var client = new VarizbinClient("https://varizbin.ir", "pk_test_abc", "sk_test_xyz", http))
{
    var cr = await client.CreateOrderAsync(new CreateOrderRequest
    {
        OrderId = "inv-1001",
        AmountToman = 150000,
        CustomerRef = "tg:123456",
    });
    Assert(cr.Ok && cr.HttpStatus == 200, "CreateOrderAsync succeeds");
    Assert(
        handler.LastMethod == HttpMethod.Post
        && handler.LastPath == "/api/v1/orders"
        && handler.LastApiKey == "pk_test_abc"
        && handler.LastNonce.Length >= 12
        && handler.LastSignature.Length == 64
        && handler.LastBody.Contains("\"order_id\":\"inv-1001\""),
        "CreateOrderAsync sends required HMAC + X-Nonce headers and JSON body"
    );

    await client.GetOrderAsync("inv-1001", byMerchantId: true);
    Assert(handler.LastMethod == HttpMethod.Get && handler.LastPath == "/api/v1/orders/inv-1001?by=merchant", "GetOrderAsync supports ?by=merchant");

    var tmp = Path.Combine(Path.GetTempPath(), $"vb-test-{Guid.NewGuid():N}.png");
    try
    {
        var bytes = Encoding.UTF8.GetBytes("fake-receipt-binary-content");
        await File.WriteAllBytesAsync(tmp, bytes);
        var wantHash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        await client.ClaimOrderAsync("ord_123", tmp);
        Assert(handler.LastPath == "/api/v1/orders/ord_123/claim" && handler.LastContentHash == wantHash, "ClaimOrderAsync sends multipart X-Content-SHA256");
    }
    finally
    {
        if (File.Exists(tmp)) File.Delete(tmp);
    }

    await client.CancelOrderAsync("ord_123");
    Assert(handler.LastPath == "/api/v1/orders/ord_123/cancel", "CancelOrderAsync targets cancel endpoint");

    await client.SimulatePayAsync("ord_123");
    Assert(handler.LastPath == "/api/v1/orders/ord_123/simulate-pay", "SimulatePayAsync targets simulate-pay endpoint");
}

// 3. Webhook verification
using (var c = new VarizbinClient(VarizbinClient.DefaultBaseUrl, "pk_test_1", "wh_secret"))
{
    var raw = """{"event":"order.paid","event_id":"evt_1","order":{"id":"ord_1"}}""";
    var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
    string SignWh(string t, string b)
    {
        using var h = new HMACSHA256(Encoding.UTF8.GetBytes("wh_secret"));
        return Convert.ToHexString(h.ComputeHash(Encoding.UTF8.GetBytes($"{t}.{b}"))).ToLowerInvariant();
    }

    var validHeaders = new Dictionary<string, string>
    {
        ["X-Varizbin-Timestamp"] = ts,
        ["X-Varizbin-Signature"] = SignWh(ts, raw),
    };
    Assert(c.VerifyWebhook(raw, validHeaders), "VerifyWebhook accepts valid X-Varizbin-* headers");

    var legacyHeaders = new Dictionary<string, string>
    {
        ["x-unknown-timestamp"] = ts,
        ["x-unknown-signature"] = SignWh(ts, raw),
    };
    Assert(!c.VerifyWebhook(raw, legacyHeaders), "VerifyWebhook rejects unknown webhook headers");

    Assert(!c.VerifyWebhook("""{"event":"order.paid","tampered":true}""", validHeaders), "VerifyWebhook rejects tampered body");

    var oldTs = (DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 600).ToString();
    var expiredHeaders = new Dictionary<string, string>
    {
        ["X-Varizbin-Timestamp"] = oldTs,
        ["X-Varizbin-Signature"] = SignWh(oldTs, raw),
    };
    Assert(!c.VerifyWebhook(raw, expiredHeaders), "VerifyWebhook rejects expired timestamp");
}

Console.WriteLine($"\nSummary: {passed} passed, {failed} failed.");
return failed > 0 ? 1 : 0;

sealed class RecordingHandler : HttpMessageHandler
{
    public HttpMethod LastMethod { get; private set; } = HttpMethod.Get;
    public string LastPath { get; private set; } = "";
    public string LastApiKey { get; private set; } = "";
    public string LastNonce { get; private set; } = "";
    public string LastContentHash { get; private set; } = "";
    public string LastSignature { get; private set; } = "";
    public string LastBody { get; private set; } = "";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        LastMethod = request.Method;
        LastPath = request.RequestUri?.PathAndQuery ?? "";
        LastApiKey = request.Headers.TryGetValues("X-API-Key", out var k) ? k.FirstOrDefault() ?? "" : "";
        LastNonce = request.Headers.TryGetValues("X-Nonce", out var n) ? n.FirstOrDefault() ?? "" : "";
        LastContentHash = request.Headers.TryGetValues("X-Content-SHA256", out var ch) ? ch.FirstOrDefault() ?? "" : "";
        LastSignature = request.Headers.TryGetValues("X-Signature", out var s) ? s.FirstOrDefault() ?? "" : "";
        LastBody = request.Content is not null ? await request.Content.ReadAsStringAsync(ct) : "";
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"ok":true,"data":{"id":"ord_123","status":"pending"}}""", Encoding.UTF8, "application/json"),
        };
    }
}
