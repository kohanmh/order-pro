using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;
using System.Text.Json;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.Complete;

internal sealed class CompleteVisitCommandHandler(
    IVisitorProfileCommandRepository visitorProfiles,
    IRouteVisitCommandRepository visits,
    IAssistedOrderCommandRepository orders,
    IVisitActivityCommandRepository activities,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CompleteVisitCommand, FieldSalesResourceResponse>
{
    public async Task<Result<FieldSalesResourceResponse>> Handle(
        CompleteVisitCommand request,
        CancellationToken cancellationToken)
    {
        Result<Visitor> visitor = await VisitorLookup.GetActiveAsync(
            visitorProfiles,
            request.SubjectId,
            cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<FieldSalesResourceResponse>(visitor.Error);
        }

        RouteVisit? visit = await visits.GetOwnedAsync(visitor.Value.Id, request.VisitId, cancellationToken);
        if (visit is null)
        {
            return Result.Failure<FieldSalesResourceResponse>(SalesRouteErrors.VisitNotFound(request.VisitId));
        }

        if (visit.Status == "done")
        {
            return visit.Outcome == request.Outcome
                && visit.OutcomeNote == (request.Note ?? string.Empty).Trim()
                && visit.AssistedOrderId == request.AssistedOrderId
                    ? new FieldSalesResourceResponse(visit.Id, true)
                    : Result.Failure<FieldSalesResourceResponse>(FieldSalesErrors.IdempotencyConflict);
        }

        if (string.Equals(request.Outcome, "ordered", StringComparison.Ordinal))
        {
            if (request.AssistedOrderId is null || request.AssistedOrderId == Guid.Empty)
            {
                return Result.Failure<FieldSalesResourceResponse>(SalesRouteErrors.OrderRequired);
            }

            AssistedOrder? assisted = await orders.GetByIdAsync(request.AssistedOrderId.Value, cancellationToken);
            if (assisted is not null
                && (assisted.VisitId != visit.Id
                    || assisted.CustomerId != visit.CustomerId
                    || assisted.StoreId != visit.StoreId
                    || assisted.VisitorId != visit.VisitorId))
            {
                return Result.Failure<FieldSalesResourceResponse>(SalesRouteErrors.OrderMismatch);
            }
        }

        DateTime now = clock.UtcNow;
        Result completed = visit.Complete(request.Outcome, request.Note, request.AssistedOrderId, now);
        if (completed.IsFailure)
        {
            return Result.Failure<FieldSalesResourceResponse>(completed.Error);
        }

        Result<VisitActivity> activity = VisitActivity.Create(
            visit.Id,
            visitor.Value.UserId,
            VisitActivityActions.VisitCompleted,
            JsonSerializer.Serialize(new
            {
                outcome = visit.Outcome,
                note = visit.OutcomeNote
            }),
            now);
        if (activity.IsFailure)
        {
            return Result.Failure<FieldSalesResourceResponse>(activity.Error);
        }

        activities.Add(activity.Value);

        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<FieldSalesResourceResponse>(save.Error)
            : new FieldSalesResourceResponse(visit.Id, false);
    }
}
