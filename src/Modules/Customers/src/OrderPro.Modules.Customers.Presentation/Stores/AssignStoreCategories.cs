using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.Stores.Commands.AssignStoreCategories;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class AssignStoreCategories : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("stores/{storeId:guid}/categories", async (
            Guid storeId,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new AssignStoreCategoriesCommand(storeId, request.CategoryIds ?? []),
                cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Manage)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stores);
    }

    internal sealed class Request
    {
        public IReadOnlyList<Guid>? CategoryIds { get; init; }
    }
}
