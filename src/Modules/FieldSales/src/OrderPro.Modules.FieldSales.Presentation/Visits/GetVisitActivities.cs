using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitActivities;

namespace OrderPro.Modules.FieldSales.Presentation.Visits;

internal sealed class GetVisitActivities : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/admin/visits/{visitId:guid}/activities", async (
            Guid visitId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<VisitActivityResponse>> result = await sender.Send(
                new GetVisitActivitiesQuery(visitId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadFieldSales)
        .Produces<IReadOnlyList<VisitActivityResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visits);
    }
}
