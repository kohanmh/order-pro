namespace OrderPro.Modules.Finance.Application.Wallets.Commands.BulkReviewWalletTopUps;

public sealed record BulkReviewWalletTopUpLine(Guid TopUpId, string RowVersion);

public sealed record BulkReviewWalletTopUpsCommand(
    Guid ActorId,
    bool Approve,
    string ReviewNote,
    string IdempotencyKey,
    IReadOnlyList<BulkReviewWalletTopUpLine> Lines) : ICommand<BulkReviewWalletTopUpsResponse>;
