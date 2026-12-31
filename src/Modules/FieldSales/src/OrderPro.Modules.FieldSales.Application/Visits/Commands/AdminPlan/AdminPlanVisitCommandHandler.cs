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

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.AdminPlan;

internal sealed class AdminPlanVisitCommandHandler(
    IVisitorProfileCommandRepository visitorProfiles,
    ISalesRouteCommandRepository routes,
    IRouteStoreCommandRepository stores,
    IRouteVisitCommandRepository visits,
    IDateTimeProvider clock,
    IFieldSalesTransactionExecutor transaction) : ICommandHandler<AdminPlanVisitCommand, FieldSalesResourceResponse>
{
    public Task<Result<FieldSalesResourceResponse>> Handle(
        AdminPlanVisitCommand request,
        CancellationToken cancellationToken) =>
        transaction.ExecuteSerializableAsync(async ct =>
        {
            Result<Visitor> visitor = await VisitorLookup.GetActiveAsync(
                visitorProfiles,
                request.VisitorId,
                ct);
            if (visitor.IsFailure)
            {
                return Result.Failure<FieldSalesResourceResponse>(visitor.Error);
            }

            SalesRoute? route = await routes.GetByIdAsync(request.RouteId, ct);
            if (route is null || !route.IsActive)
            {
                return Result.Failure<FieldSalesResourceResponse>(SalesRouteErrors.NotFound(request.RouteId));
            }

            RouteStore? stop = await stores.GetActiveStopAsync(request.RouteId, request.StoreId, ct);
            if (stop is null)
            {
                return Result.Failure<FieldSalesResourceResponse>(SalesRouteErrors.StoreNotOnRoute);
            }

            string clientKey = $"admin:{visitor.Value.Id:D}:{request.StoreId:D}:{request.VisitDate:yyyy-MM-dd}";
            RouteVisit? existing = await visits.GetByClientOperationAsync(clientKey, ct);
            if (existing is not null)
            {
                return new FieldSalesResourceResponse(existing.Id, true);
            }

            Result<RouteVisit> planned = RouteVisit.Plan(
                request.RouteId,
                visitor.Value.Id,
                request.StoreId,
                stop.CustomerId,
                request.VisitDate.ToDateTime(TimeOnly.MinValue),
                stop.Sequence,
                clientKey,
                clock.UtcNow);
            if (planned.IsFailure)
            {
                return Result.Failure<FieldSalesResourceResponse>(planned.Error);
            }

            visits.Add(planned.Value);
            return new FieldSalesResourceResponse(planned.Value.Id, false);
        },
        FieldSalesErrors.ConcurrencyConflict,
        FieldSalesErrors.IdempotencyConflict,
        cancellationToken);
}
