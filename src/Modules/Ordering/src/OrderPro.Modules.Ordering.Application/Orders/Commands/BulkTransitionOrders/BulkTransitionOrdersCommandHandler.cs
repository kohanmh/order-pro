using MediatR;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Orders.Commands.TransitionOrder;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.BulkTransitionOrders;

internal sealed class BulkTransitionOrdersCommandHandler(ISender sender)
    : ICommandHandler<BulkTransitionOrdersCommand, BulkTransitionOrdersResponse>
{
    public async Task<Result<BulkTransitionOrdersResponse>> Handle(
        BulkTransitionOrdersCommand request,
        CancellationToken cancellationToken)
    {
        var lines = new List<BulkTransitionResultLine>();
        int success = 0, skipped = 0, failed = 0;
        int index = 0;
        foreach (BulkTransitionLine line in request.Lines ?? [])
        {
            index++;
            Result<OrderStateResponse> result = await sender.Send(
                new TransitionOrderCommand(
                    request.ActorUserId,
                    line.OrderId,
                    request.Action,
                    line.RowVersion,
                    $"{request.IdempotencyKey}:{index:D4}",
                    request.Reason),
                cancellationToken);
            if (result.IsFailure)
            {
                failed++;
                lines.Add(new BulkTransitionResultLine(line.OrderId, "failed", result.Error.Description));
                continue;
            }

            if (result.Value.IsReplay)
            {
                skipped++;
                lines.Add(new BulkTransitionResultLine(line.OrderId, "skipped", null));
                continue;
            }

            success++;
            lines.Add(new BulkTransitionResultLine(line.OrderId, "success", null));
        }

        return new BulkTransitionOrdersResponse(success, skipped, failed, lines);
    }
}
