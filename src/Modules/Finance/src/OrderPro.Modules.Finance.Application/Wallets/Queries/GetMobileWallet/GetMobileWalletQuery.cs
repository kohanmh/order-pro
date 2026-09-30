using OrderPro.Modules.Finance.Application.Wallets;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetMobileWallet;

public sealed record MobileWalletTransactionResponse(
    Guid Id,
    string Type,
    long AmountMinorUnits,
    long BalanceAfterMinorUnits,
    string Description,
    DateTime CreatedAtUtc);

public sealed record MobileWalletTopUpResponse(
    Guid Id,
    long AmountMinorUnits,
    string ReferenceNumber,
    string Status,
    string? ReceiptObjectKey);

public sealed record MobileWalletResponse(
    long BalanceMinorUnits,
    bool IsActive,
    IReadOnlyList<MobileWalletTransactionResponse> Transactions,
    IReadOnlyList<MobileWalletTopUpResponse> TopUps);

public static class MobileWalletMapping
{
    public static MobileWalletResponse From(WalletPortalResponse value) =>
        new(
            value.BalanceMinorUnits,
            value.IsActive,
            value.Transactions
                .Select(item => new MobileWalletTransactionResponse(
                    item.Id,
                    item.Type,
                    item.AmountMinorUnits,
                    item.BalanceAfterMinorUnits,
                    item.Description,
                    item.CreatedAtUtc))
                .ToArray(),
            value.TopUps
                .Select(item => new MobileWalletTopUpResponse(
                    item.Id,
                    item.AmountMinorUnits,
                    item.ReferenceNumber,
                    item.Status,
                    item.ReceiptObjectKey))
                .ToArray());
}
