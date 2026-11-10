using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethod;

namespace OrderPro.Modules.Ordering.Presentation.Methods;

internal sealed class GetOrderMethod : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/methods/{kind}/{id:guid}", async (
            string kind,
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<OrderMethodDetailResponse> result =
                await sender.Send(new GetOrderMethodQuery(kind, id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerMethodsRead)
        .Produces<Result<OrderMethodDetailResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Methods);
    }
}
