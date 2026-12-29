using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetAll;

namespace OrderPro.Modules.Customers.Presentation.CustomerCategories;

internal sealed class GetAllCustomerCategories : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("customer-categories/all", async (
            bool? onlyActive,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetAllCustomerCategoriesQuery(OnlyActive: onlyActive ?? true, SearchTerm: searchTerm ?? "");

            Result<IReadOnlyList<CustomerCategoryLookupResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.MasterData)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.CustomerCategories);
    }
}