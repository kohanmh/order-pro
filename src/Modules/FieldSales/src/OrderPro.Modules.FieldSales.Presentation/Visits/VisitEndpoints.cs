using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.Visits;

namespace OrderPro.Modules.FieldSales.Presentation.Visits;

internal sealed class GetVisitorVisits : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/visits", async (
            DateOnly? day,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result<IReadOnlyList<RouteVisitResponse>> result =
                await sender.Send(new GetVisitorVisitsQuery(subjectId, day), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<IReadOnlyList<RouteVisitResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }
}

internal sealed class GetVisitorVisit : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/visits/{visitId:guid}", async (
            Guid visitId,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result<RouteVisitResponse> result =
                await sender.Send(new GetVisitorVisitQuery(subjectId, visitId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<RouteVisitResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }
}

internal sealed class GetVisitSync : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/sync", async (
            string? cursor,
            int? limit,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result<VisitSyncPageResponse> result =
                await sender.Send(new GetVisitSyncQuery(subjectId, cursor, limit), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<VisitSyncPageResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }
}

internal sealed class GetTodayPlan : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/today-plan", async (
            DateOnly? day,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result<DailyVisitSummaryResponse> result =
                await sender.Send(new GetTodayPlanQuery(subjectId, day), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<DailyVisitSummaryResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }
}

internal sealed class PlanVisit : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/visits", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result<FieldSalesResourceResponse> result = await sender.Send(
                new PlanVisitCommand(
                    subjectId,
                    request.RouteId,
                    request.StoreId,
                    request.CustomerId,
                    request.VisitDate,
                    request.Sequence,
                    request.ClientOperationId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }

    internal sealed class Request
    {
        public Guid RouteId { get; init; }
        public Guid StoreId { get; init; }
        public Guid CustomerId { get; init; }
        public DateTime VisitDate { get; init; }
        public int Sequence { get; init; }
        public string ClientOperationId { get; init; } = string.Empty;
    }
}

internal sealed class StartVisit : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/visits/start", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result<FieldSalesResourceResponse> result =
                await sender.Send(new StartVisitCommand(subjectId, request.VisitId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }

    internal sealed class Request
    {
        public Guid VisitId { get; init; }
    }
}

internal sealed class CheckInVisit : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/visits/check-in", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result<VisitCheckInResponse> result = await sender.Send(
                new CheckInVisitCommand(
                    subjectId,
                    request.VisitId,
                    request.Latitude,
                    request.Longitude,
                    request.NfcTagUid,
                    request.NfcSignatureValid,
                    request.QrCode),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }

    internal sealed class Request
    {
        public Guid VisitId { get; init; }
        public decimal? Latitude { get; init; }
        public decimal? Longitude { get; init; }
        public string? NfcTagUid { get; init; }
        public bool? NfcSignatureValid { get; init; }
        public string? QrCode { get; init; }
    }
}

internal sealed class CompleteVisit : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/visits/complete", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result<FieldSalesResourceResponse> result = await sender.Send(
                new CompleteVisitCommand(subjectId, request.VisitId, request.Outcome, request.Note, request.AssistedOrderId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }

    internal sealed class Request
    {
        public Guid VisitId { get; init; }
        public string Outcome { get; init; } = string.Empty;
        public string? Note { get; init; }
        public Guid? AssistedOrderId { get; init; }
    }
}

internal sealed class SubmitAssistedOrder : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/assisted-orders", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result<FieldSalesResourceResponse> result = await sender.Send(
                new SubmitAssistedOrderCommand(subjectId, request.VisitId, request.ClientOperationId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.AssistedOrders);
    }

    internal sealed class Request
    {
        public Guid VisitId { get; init; }
        public string ClientOperationId { get; init; } = string.Empty;
    }
}

internal sealed class OverrideVisit : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/admin/visits/{id:guid}/override", async (
            Guid id,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            bool hasManage = CurrentUser.HasPermission(claims, Permissions.ManageFieldSales);
            Result<AdminRouteVisitResponse> result = await sender.Send(
                new OverrideVisitCommand(id, actorId, request.Reason, hasManage),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadFieldSales)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }

    internal sealed class Request
    {
        public string Reason { get; init; } = string.Empty;
    }
}

internal sealed class PlanForDay : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/admin/plan-for-day", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<GenerateDailyVisitsResponse> result = await sender.Send(
                new GenerateDailyVisitsCommand(request.Day, request.DaysAhead),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageFieldSales)
        .Produces<Result<GenerateDailyVisitsResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }

    internal sealed class Request
    {
        public DateOnly? Day { get; init; }
        public int? DaysAhead { get; init; }
    }
}
