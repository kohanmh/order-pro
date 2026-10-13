using MediatR;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Wallets.Commands.ReviewWalletTopUp;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.BulkReviewWalletTopUps;

internal sealed class BulkReviewWalletTopUpsCommandHandler(ISender sender)
    : ICommandHandler<BulkReviewWalletTopUpsCommand, BulkReviewWalletTopUpsResponse>
{
    public async Task<Result<BulkReviewWalletTopUpsResponse>> Handle(
        BulkReviewWalletTopUpsCommand request,
        CancellationToken cancellationToken)
    {
        var lines = new List<BulkReviewWalletTopUpResultLine>();
        int success = 0;
        int skipped = 0;
        int failed = 0;
        int index = 0;

        foreach (BulkReviewWalletTopUpLine line in request.Lines)
        {
            index++;
            Result<WalletTopUpResponse> result = await sender.Send(
                new ReviewWalletTopUpCommand(
                    request.ActorId,
                    line.TopUpId,
                    request.Approve,
                    request.ReviewNote,
                    line.RowVersion,
                    $"{request.IdempotencyKey}:{index:D4}"),
                cancellationToken);

            if (result.IsFailure)
            {
                failed++;
                lines.Add(new BulkReviewWalletTopUpResultLine(
                    line.TopUpId,
                    "failed",
                    result.Error.Description));
                continue;
            }

            if (result.Value.Replayed)
            {
                skipped++;
                lines.Add(new BulkReviewWalletTopUpResultLine(line.TopUpId, "skipped", null));
                continue;
            }

            success++;
            lines.Add(new BulkReviewWalletTopUpResultLine(line.TopUpId, "success", null));
        }

        return new BulkReviewWalletTopUpsResponse(success, skipped, failed, lines);
    }
}
