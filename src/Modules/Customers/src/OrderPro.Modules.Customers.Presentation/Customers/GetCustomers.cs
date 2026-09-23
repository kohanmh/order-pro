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
                SearchTerm: request.SearchTerm ?? "");

            Result<PaginatedResult<CustomerItemResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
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
}