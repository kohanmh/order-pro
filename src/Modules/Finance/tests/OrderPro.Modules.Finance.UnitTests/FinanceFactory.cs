using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.InvoiceLines;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.UnitTests;

internal static class FinanceFactory
{
    public static T Value<T>(Result<T> result)
    {
        Assert.True(result.IsSuccess, result.Error.Description);
        return result.Value;
    }

    public static void Ok(Result result) => Assert.True(result.IsSuccess, result.Error.Description);

    public static Wallet Wallet(Guid? customerId = null, long balance = 0) =>
        Value(Domain.Wallets.Wallet.Open(customerId ?? Guid.NewGuid(), balance));

    public static Invoice Invoice(Guid? customerId = null, Guid? orderId = null, string currency = "IRR")
    {
        DateTime now = DateTime.UtcNow;
        return Value(Domain.Invoices.Invoice.Create(
            customerId ?? Guid.NewGuid(),
            orderId ?? Guid.NewGuid(),
            currency,
            now));
    }

    public static InvoiceLine Line(
        Invoice invoice,
        long unitPrice,
        int quantity = 1,
        Guid? productId = null,
        long discount = 0,
        decimal taxPercent = 0,
        long tax = 0,
        string name = "Product",
        string sku = "SKU",
        string unit = "pack",
        string vendor = "Vendor")
    {
        InvoiceLine line = Value(InvoiceLine.Create(
            invoice.Id,
            productId ?? Guid.NewGuid(),
            null,
            name,
            sku,
            unit,
            vendor,
            quantity,
            unitPrice,
            0,
            discount,
            taxPercent,
            tax));
        Ok(invoice.AddLine(line));
        return line;
    }

    public static WalletTopUpRequest TopUp(
        Guid customerId,
        Guid actorId,
        long amount = 20_000,
        string key = "submit",
        string? fingerprint = null,
        string reference = "",
        string? receipt = null)
    {
        return Value(WalletTopUpRequest.Submit(
            Guid.NewGuid(),
            customerId,
            actorId,
            amount,
            reference,
            receipt,
            string.Empty,
            key,
            fingerprint ?? new string('F', 64),
            DateTime.UtcNow));
    }

    public static CreditAccount Credit(Guid? customerId = null, long limit = 1_000) =>
        Value(CreditAccount.Open(customerId ?? Guid.NewGuid(), limit));

    public static string Hash(char value) => new(value, 64);
}
