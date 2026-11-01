using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.FieldSales.Application.Visitors.Commands.RecordLocation;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetLocationHistory;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetLiveLocations;

namespace OrderPro.Modules.FieldSales.Presentation.Visitors;

internal sealed class RecordVisitorLocation : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/locations", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid subjectId))
            {
                return Results.Unauthorized();
            }

            Result result = await sender.Send(
                new RecordVisitorLocationCommand(
                    subjectId,
                    request.Latitude,
                    request.Longitude,
                    request.AccuracyMeters,
                    request.AltitudeMeters,
                    request.SpeedMetersPerSecond,
                    request.HeadingDegrees,
                    request.CapturedAtUtc),
                cancellationToken);
            return result.Match(Results.NoContent, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visitors);
    }

    internal sealed class Request
    {
        public decimal Latitude { get; init; }
        public decimal Longitude { get; init; }
        public decimal? AccuracyMeters { get; init; }
        public decimal? AltitudeMeters { get; init; }
        public decimal? SpeedMetersPerSecond { get; init; }
        public decimal? HeadingDegrees { get; init; }
        public DateTime CapturedAtUtc { get; init; }
    }
}

internal sealed class GetLiveVisitorLocations : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/admin/locations/live", async (
            int? activeWithinMinutes,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<LiveVisitorLocationResponse>> result = await sender.Send(
                new GetLiveVisitorLocationsQuery(activeWithinMinutes ?? 2),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadFieldSales)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visitors);
    }
}

internal sealed class GetVisitorLocationHistory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/admin/locations/{visitorId:guid}/history", async (
            Guid visitorId,
            DateTime fromUtc,
            DateTime toUtc,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<VisitorLocationHistoryResponse> result = await sender.Send(
                new GetVisitorLocationHistoryQuery(visitorId, fromUtc, toUtc),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadFieldSales)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visitors);
    }
}
