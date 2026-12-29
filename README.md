# Varizbin C# / .NET SDK

[![CI](https://github.com/varizbin/varizbin-csharp/actions/workflows/ci.yml/badge.svg)](https://github.com/varizbin/varizbin-csharp/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-black.svg)](LICENSE)

Official, zero-dependency C# / .NET 8+ SDK for **[Varizbin (واریزبین)](https://varizbin.ir)** — automated card-to-card payment verification for Telegram and Bale bots.

- Direct deposit to seller bank card (zero commission, non-custodial)
- HMAC-SHA256 request signing with mandatory `X-Nonce` and `X-Content-SHA256` on receipt uploads
- Supports both **Webhook** (`X-Varizbin-Signature`) and **Long Polling** (`GET /api/v1/orders/{id}`)
- Full documentation: [https://varizbin.ir/docs](https://varizbin.ir/docs)
- Persian guide: [README.fa.md](README.fa.md)

## Quick Start

Add `src/Varizbin.Sdk/Varizbin.Sdk.csproj` (or copy `VarizbinClient.cs`) into your project:

```csharp
using Varizbin.Sdk;

using var client = new VarizbinClient(
    "https://varizbin.ir",
    Environment.GetEnvironmentVariable("VARIZBIN_API_KEY")!,
    Environment.GetEnvironmentVariable("VARIZBIN_API_SECRET")!
);

var order = await client.CreateOrderAsync(new CreateOrderRequest
{
    OrderId = "inv-1001",
    AmountToman = 150000,
    CustomerRef = "tg:123456789",
});

Console.WriteLine(order.Data);
```

## Included Files

- `src/Varizbin.Sdk/VarizbinClient.cs` — Primary client (`CreateOrderAsync`, `GetOrderAsync`, `ClaimOrderAsync`, `CancelOrderAsync`, `SimulatePayAsync`, `VerifyWebhook`)
- `examples/BotExample.cs` — Telegram & Bale long-polling bot example
- `examples/WebhookExample.cs` — ASP.NET Core Minimal API signed webhook receiver example
- `examples/TelegramBotExample.cs` — Telegram.Bot integration reference snippet
- `.env.example` — Environment variable template (never commit real secrets)
- `tests/Varizbin.Sdk.Tests/` — Self-contained offline test runner

## Run Tests

```bash
dotnet build src/Varizbin.Sdk/Varizbin.Sdk.csproj
dotnet run --project tests/Varizbin.Sdk.Tests/Varizbin.Sdk.Tests.csproj
```

## Links

- Website: [https://varizbin.ir](https://varizbin.ir)
- API Docs: [https://varizbin.ir/docs](https://varizbin.ir/docs)
- Guides: [https://varizbin.ir/guides](https://varizbin.ir/guides)
- PHP SDK: [varizbin/varizbin-php](https://github.com/varizbin/varizbin-php)
- Node.js SDK: [varizbin/varizbin-node](https://github.com/varizbin/varizbin-node)
- Python SDK: [varizbin/varizbin-python](https://github.com/varizbin/varizbin-python)
- Go SDK: [varizbin/varizbin-go](https://github.com/varizbin/varizbin-go)
