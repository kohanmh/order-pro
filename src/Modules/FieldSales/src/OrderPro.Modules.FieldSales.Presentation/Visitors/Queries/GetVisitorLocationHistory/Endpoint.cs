using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetLocationHistory;

namespace OrderPro.Modules.FieldSales.Presentation.Visitors.GetVisitorLocationHistory;

internal sealed class Endpoint : IEndpoint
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
