using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Methods.Queries.SearchDeliveryMethods;

namespace OrderPro.Modules.Ordering.Presentation.Methods;

internal sealed class SearchDeliveryMethods : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/methods/delivery/search", async (
            [AsParameters] Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<SearchDeliveryMethodsResponse> result = await sender.Send(
                new SearchDeliveryMethodsQuery(
                    request.Q ?? "",
                    request.Active,
                    request.All,
                    request.Limit ?? 20,
                    request.Cursor),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<SearchDeliveryMethodsResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Methods);
    }

    internal sealed record Request(
        string? Q = null,
        bool? Active = null,
        bool All = false,
        int? Limit = null,
        string? Cursor = null);
}
