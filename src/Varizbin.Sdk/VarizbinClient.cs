using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Varizbin.Sdk;

/// <summary>
/// Parameters for creating a new payment order via POST /api/v1/orders.
/// </summary>
public sealed class CreateOrderRequest
{
    [JsonPropertyName("order_id")]
    public required string OrderId { get; init; }

    [JsonPropertyName("amount_toman")]
    public required long AmountToman { get; init; }

    [JsonPropertyName("customer_ref")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CustomerRef { get; init; }

    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Description { get; init; }

    [JsonPropertyName("expires_in_minutes")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ExpiresInMinutes { get; init; }
}

/// <summary>
/// Error payload returned by Varizbin API v1.
/// </summary>
public sealed class VarizbinApiError
{
    [JsonPropertyName("code")]
    public string Code { get; init; } = "";

    [JsonPropertyName("message")]
    public string Message { get; init; } = "";

    [JsonPropertyName("retry_after_seconds")]
    public int? RetryAfterSeconds { get; init; }
}

/// <summary>
/// Standard response envelope returned by Varizbin API v1.
/// </summary>
public sealed class VarizbinResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; init; }

    [JsonPropertyName("data")]
    public JsonElement? Data { get; init; }

    [JsonPropertyName("error")]
    public VarizbinApiError? Error { get; init; }

    [JsonIgnore]
    public int HttpStatus { get; set; }
}

/// <summary>
/// Official zero-dependency C# / .NET client for Varizbin (https://varizbin.ir).
/// Supports HMAC-SHA256 signing with mandatory X-Nonce, multipart receipt uploads (X-Content-SHA256),
/// Long Polling, and signed Webhook verification (X-Varizbin-Signature).
/// </summary>
public sealed class VarizbinClient : IDisposable
{
    public const string DefaultBaseUrl = "https://varizbin.ir";

    private static readonly Regex DigitsOnly = new(@"^\d+$", RegexOptions.Compiled);
    private static readonly Regex Hex64 = new(@"^[0-9a-f]{64}$", RegexOptions.Compiled);

    private readonly string _baseUrl;
    private readonly string _apiKey;
    private readonly string _apiSecret;
    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;

    public VarizbinClient(string baseUrl, string apiKey, string apiSecret, HttpClient? httpClient = null)
    {
        var cleaned = (baseUrl ?? "").Trim().TrimEnd('/');
        _baseUrl = string.IsNullOrEmpty(cleaned) ? DefaultBaseUrl : cleaned;
        _apiKey = (apiKey ?? "").Trim();
        _apiSecret = (apiSecret ?? "").Trim();
        if (httpClient is not null)
        {
            _http = httpClient;
            _ownsHttpClient = false;
        }
        else
        {
            _http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            _ownsHttpClient = true;
        }
    }

    /// <summary>
    /// Computes the lowercase hex HMAC-SHA256 signature for the canonical request string:
    /// METHOD\nPATH_WITH_QUERY\nTIMESTAMP\nNONCE\nRAW_BODY_OR_SHA256
    /// </summary>
    public string Sign(string method, string pathWithQuery, string timestamp, string nonce, string rawBodyOrHash = "")
    {
        var canonical = $"{method.ToUpperInvariant()}\n{pathWithQuery}\n{timestamp}\n{nonce}\n{rawBodyOrHash}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_apiSecret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string GenerateNonce() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();

    private static async Task<VarizbinResponse> ParseResponseAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var text = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        VarizbinResponse parsed;
        if (string.IsNullOrWhiteSpace(text))
        {
            parsed = new VarizbinResponse { Ok = response.IsSuccessStatusCode };
        }
        else
        {
            try
            {
                parsed = JsonSerializer.Deserialize<VarizbinResponse>(text) ?? new VarizbinResponse { Ok = false };
            }
            catch
            {
                parsed = new VarizbinResponse
                {
                    Ok = false,
                    Error = new VarizbinApiError { Code = "INVALID_JSON", Message = text },
                };
            }
        }
        parsed.HttpStatus = (int)response.StatusCode;
        return parsed;
    }

    public async Task<VarizbinResponse> RequestAsync(
        HttpMethod method,
        string pathWithQuery,
        object? body = null,
        CancellationToken ct = default)
    {
        var upperMethod = method.Method.ToUpperInvariant();
        var rawBody = body is not null && upperMethod != "GET" ? JsonSerializer.Serialize(body) : "";
        var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var nonce = GenerateNonce();
        var sig = Sign(upperMethod, pathWithQuery, ts, nonce, rawBody);

        using var req = new HttpRequestMessage(method, _baseUrl + pathWithQuery);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        req.Headers.TryAddWithoutValidation("X-API-Key", _apiKey);
        req.Headers.TryAddWithoutValidation("X-Timestamp", ts);
        req.Headers.TryAddWithoutValidation("X-Nonce", nonce);
        req.Headers.TryAddWithoutValidation("X-Signature", sig);

        if (rawBody.Length > 0)
        {
            req.Content = new StringContent(rawBody, Encoding.UTF8, "application/json");
        }

        using var res = await _http.SendAsync(req, ct).ConfigureAwait(false);
        return await ParseResponseAsync(res, ct).ConfigureAwait(false);
    }

    public Task<VarizbinResponse> CreateOrderAsync(CreateOrderRequest request, CancellationToken ct = default) =>
        RequestAsync(HttpMethod.Post, "/api/v1/orders", request, ct);

    public Task<VarizbinResponse> GetOrderAsync(string orderId, bool byMerchantId = false, CancellationToken ct = default)
    {
        var q = byMerchantId ? "?by=merchant" : "";
        return RequestAsync(HttpMethod.Get, $"/api/v1/orders/{Uri.EscapeDataString(orderId)}{q}", null, ct);
    }

    public async Task<VarizbinResponse> ClaimOrderAsync(
        string orderId,
        string? receiptFilePath = null,
        bool byMerchantId = false,
        CancellationToken ct = default)
    {
        var q = byMerchantId ? "?by=merchant" : "";
        var pathWithQuery = $"/api/v1/orders/{Uri.EscapeDataString(orderId)}/claim{q}";
        if (string.IsNullOrWhiteSpace(receiptFilePath))
        {
            return await RequestAsync(HttpMethod.Post, pathWithQuery, new { }, ct).ConfigureAwait(false);
        }

        var fileBytes = await File.ReadAllBytesAsync(receiptFilePath, ct).ConfigureAwait(false);
        var bodyHash = Convert.ToHexString(SHA256.HashData(fileBytes)).ToLowerInvariant();
        var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var nonce = GenerateNonce();
        var sig = Sign("POST", pathWithQuery, ts, nonce, bodyHash);

        using var form = new MultipartFormDataContent();
        using var fileContent = new ByteArrayContent(fileBytes);
        form.Add(fileContent, "receipt", Path.GetFileName(receiptFilePath));

        using var req = new HttpRequestMessage(HttpMethod.Post, _baseUrl + pathWithQuery) { Content = form };
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        req.Headers.TryAddWithoutValidation("X-API-Key", _apiKey);
        req.Headers.TryAddWithoutValidation("X-Timestamp", ts);
        req.Headers.TryAddWithoutValidation("X-Nonce", nonce);
        req.Headers.TryAddWithoutValidation("X-Content-SHA256", bodyHash);
        req.Headers.TryAddWithoutValidation("X-Signature", sig);

        using var res = await _http.SendAsync(req, ct).ConfigureAwait(false);
        return await ParseResponseAsync(res, ct).ConfigureAwait(false);
    }

    public Task<VarizbinResponse> CancelOrderAsync(string orderId, bool byMerchantId = false, CancellationToken ct = default)
    {
        var q = byMerchantId ? "?by=merchant" : "";
        return RequestAsync(HttpMethod.Post, $"/api/v1/orders/{Uri.EscapeDataString(orderId)}/cancel{q}", new { }, ct);
    }

    public Task<VarizbinResponse> SimulatePayAsync(string orderId, bool byMerchantId = false, CancellationToken ct = default)
    {
        var q = byMerchantId ? "?by=merchant" : "";
        return RequestAsync(HttpMethod.Post, $"/api/v1/orders/{Uri.EscapeDataString(orderId)}/simulate-pay{q}", new { }, ct);
    }

    /// <summary>
    /// Verifies a Varizbin webhook signature using X-Varizbin-* headers.
    /// </summary>
    public bool VerifyWebhook(string rawBody, IDictionary<string, string> headers, long maxAgeSeconds = 300)
    {
        if (headers is null) return false;
        var norm = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in headers)
        {
            norm[kv.Key] = (kv.Value ?? "").Trim();
        }

        var ts = norm.TryGetValue("X-Varizbin-Timestamp", out var vTs) ? vTs : "";
        var sig = (norm.TryGetValue("X-Varizbin-Signature", out var vSig) ? vSig : "").ToLowerInvariant();

        if (!DigitsOnly.IsMatch(ts) || !Hex64.IsMatch(sig)) return false;
        if (!long.TryParse(ts, out var tsLong)) return false;
        if (Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - tsLong) > (maxAgeSeconds > 0 ? maxAgeSeconds : 300))
            return false;

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_apiSecret));
        var expected = hmac.ComputeHash(Encoding.UTF8.GetBytes($"{ts}.{rawBody}"));
        var got = Convert.FromHexString(sig);
        return CryptographicOperations.FixedTimeEquals(expected, got);
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _http.Dispose();
        }
    }
}
