using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCategories;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class GetAssignedCustomerCategories : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("customers/{customerId:guid}/categories", async (
            Guid customerId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<CustomerCategoryResponse>> result =
                await sender.Send(new GetCustomerCategoriesQuery(customerId), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        // Storefront Catalog homepage resolves audience over HTTP with the
        // caller's Bearer; Customer tokens do not carry customers-read.
        .RequireAuthorization(Permissions.CustomerProfileRead)
        .HasApiVersion(ApiVersions.V1)
        .Produces<Result<IReadOnlyList<CustomerCategoryResponse>>>(StatusCodes.Status200OK, "application/json")
        .WithTags(Tags.Customers);
    }
}
