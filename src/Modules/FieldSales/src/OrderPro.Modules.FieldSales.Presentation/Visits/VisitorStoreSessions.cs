using System.Security.Claims;
using System.Security.Cryptography;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisit;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisits;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Presentation.Visits;

internal sealed class OpenVisitorStoreSession : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/visits/{visitId:guid}/store-session", async (
            Guid visitId,
            ClaimsPrincipal claims,
            ISender sender,
            ICacheService cache,
            IVisitorProfileRepository visitorProfiles,
            IVisitActivityRepository activities,
            IDateTimeProvider clock,
            IUnitOfWork unitOfWork,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result<RouteVisitResponse> visit = await sender.Send(
                new GetVisitorVisitQuery(subjectId, visitId), cancellationToken);
            if (visit.IsFailure)
            {
                return ApiResults.Problem(visit);
            }

            if (visit.Value.Status is "done" or "skipped")
            {
                return Results.Forbid();
            }

            VisitorProfile? visitor = await visitorProfiles.GetActiveBySubjectAsync(subjectId, cancellationToken);
            if (visitor is null)
            {
                return Results.Forbid();
            }

            Result<VisitActivity> activity = VisitActivity.Create(
                visit.Value.Id,
                visitor.UserId,
                VisitActivityActions.StoreEntered,
                "{}",
                clock.UtcNow);
            if (activity.IsFailure)
            {
                return ApiResults.Problem(activity);
            }

            activities.Insert(activity.Value);
            Result saved = await unitOfWork.SaveAsync(
                FieldSalesErrors.ConcurrencyConflict,
                FieldSalesErrors.IdempotencyConflict,
                cancellationToken);
            if (saved.IsFailure)
            {
                return ApiResults.Problem(saved);
            }

            string handle = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var scope = new VisitorStoreSession(
                subjectId,
                visitor.UserId,
                visit.Value.Id,
                visit.Value.CustomerId,
                visit.Value.StoreId);
            await cache.SetAsync(
                VisitorStoreSessionContract.CacheKey(handle),
                scope,
                TimeSpan.FromMinutes(15),
                cancellationToken);

            return Results.Ok(new StoreSessionResponse(
                handle,
                scope.VisitId,
                scope.CustomerId,
                scope.StoreId));
        })
        .RequireAuthorization(Permissions.VisitorAppAccess)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }

    internal sealed record StoreSessionResponse(
        string Session,
        Guid VisitId,
        Guid CustomerId,
        Guid StoreId);
}

internal sealed class CloseVisitorStoreSession : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("fieldsales/store-session", async (
            HttpRequest request,
            ICacheService cache,
            CancellationToken cancellationToken) =>
        {
            string handle = request.Headers[VisitorStoreSessionContract.HeaderName].ToString().Trim();
            if (handle.Length == 64 && handle.All(Uri.IsHexDigit))
            {
                await cache.RemoveAsync(VisitorStoreSessionContract.CacheKey(handle), cancellationToken);
            }

            return Results.NoContent();
        })
        .RequireAuthorization(Permissions.VisitorAppAccess)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }
}
