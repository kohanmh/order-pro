using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class GetCustomers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("customers", async (
            [AsParameters] GetCustomersRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetCustomersQuery(
                Page: request.Page,
                PageSize: request.PageSize ?? 10,
                SearchTerm: request.SearchTerm ?? "",
                Name: request.Name ?? "",
                Code: request.Code ?? "",
                IsActive: request.IsActive,
                CustomerCategoryId: request.CustomerCategoryId,
                VendorId: request.VendorId,
                VendorBranchId: request.VendorBranchId,
                IncludeDeleted: request.IncludeDeleted ?? false,
                SortBy: request.SortBy,
                SortDirection: request.SortDirection);

            Result<PaginatedResult<CustomerItemResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .HasApiVersion(ApiVersions.V1)
        .Produces<Result<PaginatedResult<CustomerItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .WithTags(Tags.Customers);
    }
}

internal sealed class GetCustomersRequest
{
    public int Page { get; init; } = 1;
    public int? PageSize { get; init; } = 10;
    public string? SearchTerm { get; init; }
    public string? Name { get; init; }
    public string? Code { get; init; }
    public bool? IsActive { get; init; }
    public Guid? CustomerCategoryId { get; init; }
    public Guid? VendorId { get; init; }
    public Guid? VendorBranchId { get; init; }
    public bool? IncludeDeleted { get; init; }
    public string? SortBy { get; init; }
    public string? SortDirection { get; init; }
}
