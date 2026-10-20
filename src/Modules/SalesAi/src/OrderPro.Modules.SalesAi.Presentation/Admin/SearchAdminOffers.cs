using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Offers.Queries.SearchOffers;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class SearchAdminOffers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("intelligence/admin/sales-ai/offers/search", async (
            [AsParameters] Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<SearchOffersResponse> result = await sender.Send(
                new SearchOffersQuery(request.Q, request.Limit ?? 20, request.Cursor),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .Produces<Result<SearchOffersResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed record Request(string? Q = null, int? Limit = null, string? Cursor = null);
}
