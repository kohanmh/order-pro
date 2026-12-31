using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.FieldSales.Application.Visitors.Commands.RecordLocation;

namespace OrderPro.Modules.FieldSales.Presentation.Visitors.RecordVisitorLocation;

internal sealed class Endpoint : IEndpoint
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
        .RequireAuthorization(Permissions.VisitorAppAccess)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visitors);
    }
}
