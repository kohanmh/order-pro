using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
namespace OrderPro.Modules.Finance.Application.Wallets;

public sealed record WalletOperationResponse(
    Guid WalletId,
    Guid CustomerId,
    Guid OrderId,
    string Operation,
    long BalanceMinorUnits,
    bool Replayed);

public sealed record WalletResponse(Guid Id, Guid CustomerId, long BalanceMinorUnits, bool IsActive);

public sealed record WalletCustomerResponse(Guid Id, string Name);

public sealed record WalletAdminResponse(
    Guid Id,
    Guid CustomerId,
    long BalanceMinorUnits,
    bool IsActive,
    WalletCustomerResponse Customer);

public sealed record WalletLedgerResponse(
    Guid Id,
    Guid CustomerId,
    Guid OrderId,
    string Operation,
    long AmountMinorUnits,
    DateTime OccurredAtUtc);

public sealed record WalletTopUpResponse(
    Guid Id,
    Guid CustomerId,
    long AmountMinorUnits,
    string ReferenceNumber,
    string? ReceiptObjectKey,
    string Status,
    Guid? ReviewedBy,
    DateTime? ReviewedAtUtc,
    string ReviewNote,
    string RowVersion,
    bool Replayed,
    DateTime? CreatedAtUtc = null);

public sealed record WalletPortalTransactionResponse(
    Guid Id,
    string Type,
    long AmountMinorUnits,
    long BalanceAfterMinorUnits,
    string Description,
    DateTime CreatedAtUtc);

public sealed record WalletPortalResponse(
    Guid WalletId,
    Guid CustomerId,
    long BalanceMinorUnits,
    bool IsActive,
    IReadOnlyList<WalletPortalTransactionResponse> Transactions,
    IReadOnlyList<WalletTopUpResponse> TopUps);

public sealed record WalletReceiptResponse(
    string ObjectKey,
    string FileName,
    string ContentType,
    string InternalRedirect);

internal static class WalletMappings
{
    public static WalletOperationResponse Operation(
        Wallet wallet,
        Guid orderId,
        WalletOperationType operation,
        bool replayed) =>
        new(wallet.Id, wallet.CustomerId, orderId, operation.ToString(), wallet.BalanceMinorUnits, replayed);

    public static WalletTopUpResponse TopUp(WalletTopUpRequest request, bool replayed) =>
        new(
            request.Id,
            request.CustomerId,
            request.AmountMinorUnits,
            request.ReferenceNumber,
            request.ReceiptObjectKey,
            request.Status.ToString(),
            request.ReviewedBy,
            request.ReviewedAtUtc,
            request.ReviewNote,
            Convert.ToBase64String(request.RowVersion),
            replayed);

    public static WalletReceiptResponse? Receipt(string? objectKey)
    {
        string? normalized = WalletReceiptPathPolicy.Normalize(objectKey);
        if (normalized is null)
        {
            return null;
        }

        string name = normalized.Split('/')[^1];
        string extension = Path.GetExtension(name).ToLowerInvariant();
        string contentType = extension switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".pdf" => "application/pdf",
            _ => "application/octet-stream"
        };
        string redirect = "/_protected_wallet_receipts/"
            + string.Join('/', normalized.Split('/').Select(Uri.EscapeDataString));
        return new WalletReceiptResponse(normalized, name, contentType, redirect);
    }
}
