using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetAll;

namespace OrderPro.Modules.Customers.Presentation.StoreCategories;

internal sealed class GetAllStoreCategories : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("store-categories/all", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<StoreCategoryLookupResponse>> result =
                await sender.Send(new GetAllStoreCategoriesQuery(), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .WithName("GetAllStoreCategories")
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .Produces<Result<IReadOnlyList<StoreCategoryLookupResponse>>>(StatusCodes.Status200OK, "application/json")
        .WithTags(Tags.StoreCategories);
    }
}
