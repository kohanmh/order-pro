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

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.SubmitAssistedOrder;

internal sealed class SubmitAssistedOrderCommandHandler(
    IVisitorProfileCommandRepository visitorProfiles,
    IRouteVisitCommandRepository visits,
    IAssistedOrderCommandRepository orders,
    IVisitActivityCommandRepository activities,
    IDateTimeProvider clock,
    IFieldSalesTransactionExecutor transaction) : ICommandHandler<SubmitAssistedOrderCommand, FieldSalesResourceResponse>
{
    public Task<Result<FieldSalesResourceResponse>> Handle(
        SubmitAssistedOrderCommand request,
        CancellationToken cancellationToken) =>
        transaction.ExecuteSerializableAsync(async ct =>
        {
            Result<Visitor> visitor = await VisitorLookup.GetActiveAsync(
                visitorProfiles,
                request.SubjectId,
                ct);
            if (visitor.IsFailure)
            {
                return Result.Failure<FieldSalesResourceResponse>(visitor.Error);
            }

            AssistedOrder? existing = await orders.GetByClientOperationAsync(request.ClientOperationId, ct);
            if (existing is not null)
            {
                return existing.VisitorId == visitor.Value.Id && existing.VisitId == request.VisitId
                    ? new FieldSalesResourceResponse(existing.Id, true)
                    : Result.Failure<FieldSalesResourceResponse>(FieldSalesErrors.IdempotencyConflict);
            }

            RouteVisit? visit = await visits.GetOwnedAsync(visitor.Value.Id, request.VisitId, ct);
            if (visit is null)
            {
                return Result.Failure<FieldSalesResourceResponse>(SalesRouteErrors.VisitNotFound(request.VisitId));
            }

            DateTime now = clock.UtcNow;
            Result<AssistedOrder> submitted = AssistedOrder.Submit(
                request.VisitId,
                visit.CustomerId,
                visit.StoreId,
                visitor.Value.Id,
                request.ClientOperationId,
                now);
            if (submitted.IsFailure)
            {
                return Result.Failure<FieldSalesResourceResponse>(submitted.Error);
            }

            orders.Add(submitted.Value);
            Result<VisitActivity> activity = VisitActivity.Create(
                visit.Id,
                visitor.Value.UserId,
                VisitActivityActions.AssistedOrderSubmitted,
                "{}",
                now);
            if (activity.IsFailure)
            {
                return Result.Failure<FieldSalesResourceResponse>(activity.Error);
            }

            activities.Add(activity.Value);
            return new FieldSalesResourceResponse(submitted.Value.Id, false);
        },
        FieldSalesErrors.ConcurrencyConflict,
        FieldSalesErrors.IdempotencyConflict,
        cancellationToken);
}
