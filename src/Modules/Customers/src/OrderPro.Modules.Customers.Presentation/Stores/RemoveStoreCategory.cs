using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.Stores.Commands.RemoveStoreCategory;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class RemoveStoreCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("stores/{storeId:guid}/categories/{categoryId:guid}", async (
            Guid storeId,
            Guid categoryId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new RemoveStoreCategoryCommand(storeId, categoryId),
                cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Manage)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stores);
    }
}
