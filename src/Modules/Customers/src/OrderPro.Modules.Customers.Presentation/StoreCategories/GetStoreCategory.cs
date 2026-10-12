using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.Get;
using MediatR;

namespace OrderPro.Modules.Customers.Presentation.StoreCategories;

internal sealed class GetStoreCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("store-categories/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<StoreCategoryDetailResponse> result =
                await sender.Send(new GetStoreCategoryQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.MasterData)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.StoreCategories);
    }
}
