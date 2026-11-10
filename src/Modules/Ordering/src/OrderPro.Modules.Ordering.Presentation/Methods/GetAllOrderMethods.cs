using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Methods.Queries.GetAllOrderMethods;

namespace OrderPro.Modules.Ordering.Presentation.Methods;

internal sealed class GetAllOrderMethods : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/methods/{kind}/all", async (
            string kind,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<OrderMethodLookupResponse>> result =
                await sender.Send(new GetAllOrderMethodsQuery(kind), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerMethodsRead)
        .Produces<Result<IReadOnlyList<OrderMethodLookupResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Methods);
    }
}
