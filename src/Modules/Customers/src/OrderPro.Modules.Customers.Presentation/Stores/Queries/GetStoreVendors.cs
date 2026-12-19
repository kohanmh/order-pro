using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendors;

using OrderPro.Modules.Customers.Presentation;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class GetStoreVendors : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("stores/vendors", async (
            [AsParameters] Request request,
            ISender sender) =>
        {
            var query = new GetStoreVendorsQuery(
                request.Page,
                request.PageSize,
                request.StoreId,
                request.VendorId,
                request.Search);

            Result<PaginatedResult<StoreVendorResponse>> result = await sender.Send(query);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }

    internal sealed class Request
    {
        public int Page { get; init; } = 1;
        public int PageSize { get; init; } = 10;
        public Guid? StoreId { get; init; }
        public Guid? VendorId { get; init; }
        public string? Search { get; init; }
    }
}