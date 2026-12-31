using System.Security.Cryptography;
using MediatR;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisit;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisits;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.StoreSessions;

internal sealed class OpenStoreSessionCommandHandler(
    ISender sender,
    ICacheService cache,
    IVisitorProfileCommandRepository visitorProfiles,
    IVisitActivityCommandRepository activities,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<OpenStoreSessionCommand, StoreSessionOpenResult>
{
    public async Task<Result<StoreSessionOpenResult>> Handle(OpenStoreSessionCommand request, CancellationToken cancellationToken)
    {
        Result<RouteVisitResponse> visit = await sender.Send(
            new GetVisitorVisitQuery(request.SubjectId, request.VisitId), cancellationToken);
        if (visit.IsFailure)
        {
            return Result.Failure<StoreSessionOpenResult>(visit.Error);
        }

        if (visit.Value.Status is "done" or "skipped")
        {
            return new StoreSessionOpenResult(true, string.Empty, Guid.Empty, Guid.Empty, Guid.Empty);
        }

        VisitorProfile? visitor = await visitorProfiles.GetActiveBySubjectAsync(request.SubjectId, cancellationToken);
        if (visitor is null)
        {
            return new StoreSessionOpenResult(true, string.Empty, Guid.Empty, Guid.Empty, Guid.Empty);
        }

        Result<VisitActivity> activity = VisitActivity.Create(
            visit.Value.Id, visitor.UserId, VisitActivityActions.StoreEntered, "{}", clock.UtcNow);
        if (activity.IsFailure)
        {
            return Result.Failure<StoreSessionOpenResult>(activity.Error);
        }

        activities.Add(activity.Value);
        Result saved = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict, FieldSalesErrors.IdempotencyConflict, cancellationToken);
        if (saved.IsFailure)
        {
            return Result.Failure<StoreSessionOpenResult>(saved.Error);
        }

        string handle = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var scope = new VisitorStoreSession(request.SubjectId, visitor.UserId,
            visit.Value.Id, visit.Value.CustomerId, visit.Value.StoreId);
        await cache.SetAsync(VisitorStoreSessionContract.CacheKey(handle), scope,
            TimeSpan.FromMinutes(15), cancellationToken);
        return new StoreSessionOpenResult(false, handle, scope.VisitId, scope.CustomerId, scope.StoreId);
    }
}
