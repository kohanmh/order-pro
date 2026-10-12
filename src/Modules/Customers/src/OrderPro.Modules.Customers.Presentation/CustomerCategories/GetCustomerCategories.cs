using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.List;

namespace OrderPro.Modules.Customers.Presentation.CustomerCategories;

internal sealed class GetCustomerCategories : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("customer-categories", async (
            int page,
            int pageSize,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetCustomerCategoriesQuery(page, pageSize, searchTerm);

            Result<PaginatedResult<CustomerCategoryItemResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.MasterData)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.CustomerCategories);
    }
}