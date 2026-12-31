using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisits;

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
        .RequireAuthorization(Permissions.VisitorAppAccess)
        .Produces<Result<IReadOnlyList<RouteVisitResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }
}
