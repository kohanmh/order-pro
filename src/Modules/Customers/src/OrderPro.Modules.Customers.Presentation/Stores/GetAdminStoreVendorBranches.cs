using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetAdminStoreVendorBranches;
using OrderPro.Modules.Customers.Presentation;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class GetAdminStoreVendorBranches : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("customers/admin/store-vendor-branches", async (
            [AsParameters] Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<AdminStoreVendorBranchResponse>> result =
                await sender.Send(
                    new GetAdminStoreVendorBranchesQuery(
                        request.Page,
                        request.PageSize ?? 10,
                        request.SearchTerm ?? "",
                        request.StoreId,
                        request.VendorId),
                    cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stores);
    }

    internal sealed class Request
    {
        public int Page { get; init; } = 1;
        public int? PageSize { get; init; } = 10;
        public string? SearchTerm { get; init; }
        public Guid? StoreId { get; init; }
        public Guid? VendorId { get; init; }
    }
}
