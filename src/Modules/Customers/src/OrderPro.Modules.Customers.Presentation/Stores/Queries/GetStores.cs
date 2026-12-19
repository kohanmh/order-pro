using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStores;
using Microsoft.AspNetCore.Mvc;

using OrderPro.Modules.Customers.Presentation;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class GetStores : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapStoreApi().MapGet("", async (
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10,
            [FromQuery] string? customerId = null,
            [FromQuery] string? searchTerm = null,
            ISender sender = null!,
            CancellationToken cancellationToken = default) =>
        {
            Guid? customerGuid = null;
            if (!string.IsNullOrWhiteSpace(customerId)
                && !customerId.Equals("null", StringComparison.OrdinalIgnoreCase)
                && Guid.TryParse(customerId, out Guid parsed))
            {
                customerGuid = parsed;
            }
            var query = new GetStoresQuery(Page: page, PageSize: pageSize, CustomerId: customerGuid, searchTerm ?? "");

            Result<PaginatedResult<StoreItemResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read);
    }
}
