using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreCategories;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class GetAssignedStoreCategories : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("stores/{storeId:guid}/categories", async (
            Guid storeId,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<StoreCategoryResponse>> result =
                await sender.Send(new GetStoreCategoriesQuery(storeId, searchTerm ?? ""), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        // Storefront Catalog homepage resolves audience over HTTP with the
        // caller's Bearer; Customer tokens do not carry customers-read.
        .RequireAuthorization(Permissions.CustomerProfileRead)
        .HasApiVersion(ApiVersions.V1)
        .Produces<Result<IReadOnlyList<StoreCategoryResponse>>>(StatusCodes.Status200OK, "application/json")
        .WithTags(Tags.Stores);
    }
}
