using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using OrderPro.Modules.Customers.Application.Stores.Queries.SearchStores;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class SearchStores : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapStoreApi().MapGet("search", async (
            [FromQuery] string? customerId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Guid? customerGuid = null;
            if (!string.IsNullOrWhiteSpace(customerId)
                && !customerId.Equals("null", StringComparison.OrdinalIgnoreCase)
                && Guid.TryParse(customerId, out Guid parsed)
                && parsed != Guid.Empty)
            {
                customerGuid = parsed;
            }

            Result<IReadOnlyList<SearchStoreResponse>> result =
                await sender.Send(new SearchStoresQuery(customerGuid), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .WithName("SearchStores")
        .Produces<Result<IReadOnlyList<SearchStoreResponse>>>(StatusCodes.Status200OK, "application/json");
    }
}
