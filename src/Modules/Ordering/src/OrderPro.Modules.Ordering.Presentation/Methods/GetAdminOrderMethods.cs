using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Methods;
using OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethods;

namespace OrderPro.Modules.Ordering.Presentation.Methods;

internal sealed class GetAdminOrderMethods : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/methods/{kind}", async (
            string kind,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<OrderMethodResponse>> result =
                await sender.Send(new GetOrderMethodsQuery(kind, false), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<IReadOnlyList<OrderMethodResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Methods);
    }
}
