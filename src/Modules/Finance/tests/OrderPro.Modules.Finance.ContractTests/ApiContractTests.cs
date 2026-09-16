using System.Text.Json;
using Microsoft.AspNetCore.Http;
using OrderPro.Modules.Finance.Application.Capabilities.Queries.GetServiceCapabilities;
using OrderPro.Modules.Finance.Application.CreditNotes.Commands.IssueCreditNote;
using OrderPro.Modules.Finance.Application.Credits.Commands.AdjustCustomerCredit;
using OrderPro.Modules.Finance.Application.Credits.Commands.ReserveCredit;
using OrderPro.Modules.Finance.Application.Invoices.Commands.RecordPayment;
using OrderPro.Modules.Finance.Application.Reconciliation.Queries.ReconcileFinance;
using OrderPro.Modules.Finance.Application.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Commands.DebitWallet;
using OrderPro.Modules.Finance.Application.Wallets.Commands.SubmitWalletTopUp;
using OrderPro.Modules.Finance.Application.Wallets.Commands.WithdrawWallet;
using OrderPro.Modules.Finance.Presentation.Wallets;

namespace OrderPro.Modules.Finance.ContractTests;

public sealed class ApiContractTests
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public void UnifiedEnvelopeUsesCamelCaseContract()
    {
        var data = new ServiceCapabilityResponse(
            "Finance",
            ["sample"],
            "FinanceDatabase",
            "eventual");

        string json = JsonSerializer.Serialize(data, SerializerOptions);

        Assert.Contains("\"service\":\"Finance\"", json, StringComparison.Ordinal);
        Assert.Contains("\"dataOwnership\":\"FinanceDatabase\"", json, StringComparison.Ordinal);
        Assert.Contains("\"capabilities\":", json, StringComparison.Ordinal);
    }

    [Fact]
    public void ReserveCreditContractIsTenantFreeAndCarriesIdempotencyKey()
    {
        var request = new ReserveCreditCommand(Guid.NewGuid(), Guid.NewGuid(), 125_000, "order:42:credit-reserve");

        string json = JsonSerializer.Serialize(request, SerializerOptions);

        Assert.DoesNotContain("tenantId", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"idempotencyKey\":\"order:42:credit-reserve\"", json, StringComparison.Ordinal);
        Assert.Contains("\"amountMinorUnits\":125000", json, StringComparison.Ordinal);
    }

    [Fact]
    public void WalletTransactionIsTenantFreeAndOrderIdempotent()
    {
        var request = new DebitWalletCommand(Guid.NewGuid(), Guid.NewGuid(), 10, "order:1:wallet");
        string json = JsonSerializer.Serialize(request, SerializerOptions);
        Assert.DoesNotContain("tenantId", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("idempotencyKey", json, StringComparison.Ordinal);
    }

    [Fact]
    public void CustomerTopUpAndWithdrawalContractsAreTenantFreeAndIdempotent()
    {
        string topUp = JsonSerializer.Serialize(
            new SubmitWalletTopUpCommand(Guid.NewGuid(), Guid.NewGuid(), 100, "bank", "wallet_receipts/a.pdf", "note", "topup:1"),
            SerializerOptions);
        string withdrawal = JsonSerializer.Serialize(
            new WithdrawWalletCommand(Guid.NewGuid(), 50, "correction", "withdraw:1"),
            SerializerOptions);
        Assert.DoesNotContain("tenantId", topUp, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tenantId", withdrawal, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("idempotencyKey", topUp, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("idempotencyKey", withdrawal, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CreditAdjustmentIsTenantFreeAuditedAndIdempotent()
    {
        string json = JsonSerializer.Serialize(
            new AdjustCustomerCreditCommand(Guid.NewGuid(), 500, "approved correction", "adjust:1"),
            SerializerOptions);
        Assert.DoesNotContain("tenantId", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("description", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("idempotencyKey", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PaymentContractIsTenantFreeAndIdempotent()
    {
        var request = new RecordPaymentCommand(Guid.NewGuid(), 100, "card", "ref-1", "payment:1");
        string json = JsonSerializer.Serialize(request, SerializerOptions);
        Assert.DoesNotContain("tenantId", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("idempotencyKey", json, StringComparison.Ordinal);
    }

    [Fact]
    public void CreditNoteContractIsTenantFreeAndReturnBound()
    {
        var request = new IssueCreditNoteCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "accepted",
            [new IssueCreditNoteLine(Guid.NewGuid(), 2, 100, 0, 0, 0)],
            "credit:1");
        string json = JsonSerializer.Serialize(request, SerializerOptions);
        Assert.DoesNotContain("tenantId", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("returnRequestId", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("idempotencyKey", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ReconciliationContractExposesAuditableDifferenceWithoutTenant()
    {
        var response = new FinanceReconciliationResponse(
            DateTime.UtcNow,
            1,
            1,
            1,
            [new ReconciliationIssueResponse("invoice_paid", Guid.NewGuid(), 120, 100, 20)]);
        string json = JsonSerializer.Serialize(response, SerializerOptions);
        Assert.DoesNotContain("tenantId", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"differenceMinorUnits\":20", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReceiptResponseIsPrivateAndUsesInternalRedirect()
    {
        var context = new DefaultHttpContext();
        var result = new WalletReceiptResult(new WalletReceiptResponse(
            "wallet_receipts/tenant/receipt.pdf",
            "receipt.pdf",
            "application/pdf",
            "/_protected_wallet_receipts/wallet_receipts/tenant/receipt.pdf"));
        await result.ExecuteAsync(context);
        Assert.Equal("private, no-store, max-age=0", context.Response.Headers.CacheControl);
        Assert.Equal("nosniff", context.Response.Headers["X-Content-Type-Options"]);
        Assert.StartsWith(
            "/_protected_wallet_receipts/",
            context.Response.Headers["X-Accel-Redirect"].ToString(),
            StringComparison.Ordinal);
    }
}
