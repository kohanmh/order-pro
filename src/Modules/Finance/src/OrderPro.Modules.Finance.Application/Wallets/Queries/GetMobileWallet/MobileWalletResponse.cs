namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetMobileWallet;

public sealed record MobileWalletResponse(
    long BalanceMinorUnits,
    bool IsActive,
    IReadOnlyList<MobileWalletTransactionResponse> Transactions,
    IReadOnlyList<MobileWalletTopUpResponse> TopUps);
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