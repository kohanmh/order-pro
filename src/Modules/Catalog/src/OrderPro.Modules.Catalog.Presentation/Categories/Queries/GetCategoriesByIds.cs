using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetCategoriesByIds;

namespace OrderPro.Modules.Catalog.Presentation.Categories;

internal sealed class GetCategoriesByIds : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/categories/by-ids", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<CategoryLookupResponse>> result =
                await sender.Send(new GetCategoriesByIdsQuery(request.Ids ?? []), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .Produces<Result<IReadOnlyList<CategoryLookupResponse>>>(StatusCodes.Status200OK, "application/json")
        .WithTags(Tags.Categories);
    }

    internal sealed class Request
    {
        public IReadOnlyList<Guid>? Ids { get; init; }
    }
}
