using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfiles;

namespace OrderPro.Modules.FieldSales.Presentation.Visitors.GetVisitorProfiles;

internal sealed class Endpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/admin/profiles", async (
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<VisitorProfileListItemResponse>> result =
                await sender.Send(
                    new GetVisitorProfilesQuery(CurrentUser.AccessToken(httpContext)),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadFieldSales)
        .Produces<Result<IReadOnlyList<VisitorProfileListItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Visitors);
    }
}
