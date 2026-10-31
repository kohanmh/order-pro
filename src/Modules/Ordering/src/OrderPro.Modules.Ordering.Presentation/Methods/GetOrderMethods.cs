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

internal sealed class GetOrderMethods : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/methods/{kind}", async (
            string kind,
            Guid? vendorBranchId,
            HttpRequest httpRequest,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetBearer(httpRequest, out string bearer))
            {
                return Results.Unauthorized();
            }

            Result<IReadOnlyList<OrderMethodResponse>> result =
                await sender.Send(
                    new GetOrderMethodsQuery(kind, true, vendorBranchId, bearer),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<IReadOnlyList<OrderMethodResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Methods);
    }
}
