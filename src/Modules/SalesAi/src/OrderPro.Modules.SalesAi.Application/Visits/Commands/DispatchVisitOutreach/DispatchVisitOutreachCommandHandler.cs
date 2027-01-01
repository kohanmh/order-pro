using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Application.Abstractions.Marketing;
using OrderPro.Modules.SalesAi.Application.Abstractions.Notification;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Visits.Commands.DispatchVisitOutreach;

internal sealed class DispatchVisitOutreachCommandHandler(
    ISalesDecisionCommandRepository decisions, IVisitSlotCommandRepository visits,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IMarketingGateClient marketingGate,
    IVisitSmsClient sms) : ICommandHandler<DispatchVisitOutreachCommand>
{
    public async Task<Result> Handle(DispatchVisitOutreachCommand request, CancellationToken cancellationToken)
    {
        VisitSlot? visit = await visits.GetByIdAsync(request.Id, cancellationToken);
        if (visit is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        DateTime now = clock.UtcNow;
        bool allowed = await marketingGate.CanSendVisitSmsAsync(visit.VisitorUserId, cancellationToken);
        if (!allowed)
        {
            decisions.Add(SalesDecision.Record(
                SalesDecisionKind.VisitOutreach,
                visit.CustomerId,
                null,
                SalesDecisionOutcome.Blocked,
                "consent or kill-switch blocked visit SMS",
                now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Failure(SalesAiErrors.OutreachBlocked);
        }

        string idempotencyKey = visit.Id.ToString("D");
        bool queued = await sms.EnqueueAsync(
            visit.VisitorUserId,
            "Visit draft is ready.",
            idempotencyKey,
            cancellationToken);
        string outreachJson = JsonSerializer.Serialize(new
        {
            template = "visit_ready",
            status = queued ? "queued" : "failed",
            channel = "sms",
            idempotencyKey
        });
        if (!queued)
        {
            decisions.Add(SalesDecision.Record(
                SalesDecisionKind.VisitOutreach,
                visit.CustomerId,
                null,
                SalesDecisionOutcome.Blocked,
                "notification enqueue failed",
                now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Failure(SalesAiErrors.OutreachBlocked);
        }

        Result notified = visit.MarkNotified(outreachJson, now);
        if (notified.IsFailure)
        {
            return notified;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
