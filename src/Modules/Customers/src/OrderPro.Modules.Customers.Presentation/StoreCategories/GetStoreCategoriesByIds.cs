using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetCustomerCategoriesByIds;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetStoreCategoriesByIds;

namespace OrderPro.Modules.Customers.Presentation.StoreCategories;

internal sealed class GetStoreCategoriesByIds : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("store-categories/by-ids", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<CategoryNameResponse>> result =
                await sender.Send(new GetStoreCategoriesByIdsQuery(request.Ids ?? []), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.MasterData)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.StoreCategories);
    }

    internal sealed class Request
    {
        public IReadOnlyList<Guid>? Ids { get; init; }
    }
}
