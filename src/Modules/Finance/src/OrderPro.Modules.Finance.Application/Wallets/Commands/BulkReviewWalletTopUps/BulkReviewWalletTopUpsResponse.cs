namespace OrderPro.Modules.Finance.Application.Wallets.Commands.BulkReviewWalletTopUps;

public sealed record BulkReviewWalletTopUpsResponse(
    int Success,
    int Skipped,
    int Failed,
    IReadOnlyList<BulkReviewWalletTopUpResultLine> Lines);
public sealed record BulkReviewWalletTopUpResultLine(
    Guid TopUpId,
    string Status,
    string? Error);