# SDK رسمی C# / .NET واریزبین (`varizbin-csharp`)

کتابخانهٔ رسمی C# / .NET (نسخهٔ ۸ به بالا، بدون هیچ وابستگی NuGet خارجی) برای اتصال ربات‌های تلگرام و بله به **[واریزبین](https://varizbin.ir)** و تأیید خودکار پرداخت کارت‌به‌کارت.

- پول مستقیم به کارت فروشنده واریز می‌شود (صفر کارمزد)
- امضای امن `HMAC-SHA256` به‌همراه `X-Nonce` و `X-Content-SHA256` در آپلود رسید
- پشتیبانی از **Webhook** و **Long Polling** (بدون نیاز به دامنه عمومی)
- مستندات کامل آنلاین: [https://varizbin.ir/docs](https://varizbin.ir/docs)

## شروع سریع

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
```

## اجرای تست‌ها

```bash
dotnet build src/Varizbin.Sdk/Varizbin.Sdk.csproj
dotnet run --project tests/Varizbin.Sdk.Tests/Varizbin.Sdk.Tests.csproj
```

## سایر SDKهای رسمی واریزبین

- PHP SDK: [varizbin/varizbin-php](https://github.com/varizbin/varizbin-php)
- Node.js SDK: [varizbin/varizbin-node](https://github.com/varizbin/varizbin-node)
- Python SDK: [varizbin/varizbin-python](https://github.com/varizbin/varizbin-python)
- Go SDK: [varizbin/varizbin-go](https://github.com/varizbin/varizbin-go)
