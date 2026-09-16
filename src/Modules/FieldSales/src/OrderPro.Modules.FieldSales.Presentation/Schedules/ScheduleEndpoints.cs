using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.Schedules;

namespace OrderPro.Modules.FieldSales.Presentation.Schedules;

internal sealed class GetRouteSchedules : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/admin/schedules", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<RouteScheduleResponse>> result =
                await sender.Send(new GetRouteSchedulesQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<IReadOnlyList<RouteScheduleResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Schedules);
    }
}

internal sealed class CreateRouteSchedule : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/admin/schedules", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<RouteScheduleResponse> result = await sender.Send(
                new CreateRouteScheduleCommand(
                    request.RouteId,
                    request.VisitorId,
                    request.Weekday,
                    request.CycleWeeks,
                    request.CycleOffset,
                    request.IsActive),
                cancellationToken);
            return result.Match(
                schedule => Results.Created($"/fieldsales/admin/schedules/{schedule.Id}", schedule),
                ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Schedules);
    }

    internal sealed class Request
    {
        public Guid RouteId { get; init; }
        public Guid VisitorId { get; init; }
        public int Weekday { get; init; }
        public int CycleWeeks { get; init; }
        public int CycleOffset { get; init; }
        public bool IsActive { get; init; } = true;
    }
}

internal sealed class UpdateRouteSchedule : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("fieldsales/admin/schedules/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<RouteScheduleResponse> result = await sender.Send(
                new UpdateRouteScheduleCommand(
                    id,
                    request.RouteId,
                    request.VisitorId,
                    request.Weekday,
                    request.CycleWeeks,
                    request.CycleOffset,
                    request.IsActive,
                    request.RowVersion),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Schedules);
    }

    internal sealed class Request
    {
        public Guid RouteId { get; init; }
        public Guid VisitorId { get; init; }
        public int Weekday { get; init; }
        public int CycleWeeks { get; init; }
        public int CycleOffset { get; init; }
        public bool IsActive { get; init; } = true;
        public string RowVersion { get; init; } = string.Empty;
    }
}

internal sealed class GetScheduleExceptions : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/admin/exceptions", async (
            DateOnly? day,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ScheduleExceptionResponse>> result =
                await sender.Send(new GetScheduleExceptionsQuery(day), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<IReadOnlyList<ScheduleExceptionResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Schedules);
    }
}

internal sealed class CreateScheduleDayOverride : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/admin/exceptions", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<ScheduleExceptionResponse> result = await sender.Send(
                new CreateScheduleExceptionCommand(
                    request.Date,
                    request.RouteId,
                    request.VisitorId,
                    request.Action,
                    request.ReplacementVisitorId,
                    request.Reason),
                cancellationToken);
            return result.Match(
                exception => Results.Created($"/fieldsales/admin/exceptions/{exception.Id}", exception),
                ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Schedules);
    }

    internal sealed class Request
    {
        public DateOnly Date { get; init; }
        public Guid? RouteId { get; init; }
        public Guid? VisitorId { get; init; }
        public string Action { get; init; } = string.Empty;
        public Guid? ReplacementVisitorId { get; init; }
        public string Reason { get; init; } = string.Empty;
    }
}

internal sealed class UpdateScheduleDayOverride : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("fieldsales/admin/exceptions/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<ScheduleExceptionResponse> result = await sender.Send(
                new UpdateScheduleExceptionCommand(
                    id,
                    request.Date,
                    request.RouteId,
                    request.VisitorId,
                    request.Action,
                    request.ReplacementVisitorId,
                    request.Reason),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Schedules);
    }

    internal sealed class Request
    {
        public DateOnly Date { get; init; }
        public Guid? RouteId { get; init; }
        public Guid? VisitorId { get; init; }
        public string Action { get; init; } = string.Empty;
        public Guid? ReplacementVisitorId { get; init; }
        public string Reason { get; init; } = string.Empty;
    }
}
