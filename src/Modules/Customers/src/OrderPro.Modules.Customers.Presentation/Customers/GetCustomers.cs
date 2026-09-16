using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class GetCustomers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("customers", async (
            int page,
            int pageSize,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetCustomersQuery(Page: page, PageSize: pageSize, searchTerm ?? "");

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