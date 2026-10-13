using FluentValidation;
using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.BulkReviewWalletTopUps;

public sealed record BulkReviewWalletTopUpLine(Guid TopUpId, string RowVersion);

public sealed record BulkReviewWalletTopUpResultLine(
    Guid TopUpId,
    string Status,
    string? Error);

public sealed record BulkReviewWalletTopUpsResponse(
    int Success,
    int Skipped,
    int Failed,
    IReadOnlyList<BulkReviewWalletTopUpResultLine> Lines);

public sealed record BulkReviewWalletTopUpsCommand(
    Guid ActorId,
    bool Approve,
    string ReviewNote,
    string IdempotencyKey,
    IReadOnlyList<BulkReviewWalletTopUpLine> Lines) : ICommand<BulkReviewWalletTopUpsResponse>;

internal sealed class BulkReviewWalletTopUpsCommandValidator : AbstractValidator<BulkReviewWalletTopUpsCommand>
{
    public BulkReviewWalletTopUpsCommandValidator()
    {
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.ReviewNote).MaximumLength(2000);
        RuleFor(x => x.Lines).NotEmpty().Must(x => x.Count <= 100);
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(x => x.TopUpId).NotEmpty();
            line.RuleFor(x => x.RowVersion).NotEmpty();
        });
    }
}
