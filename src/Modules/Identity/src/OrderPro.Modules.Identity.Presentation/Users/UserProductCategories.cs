using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Users.Commands.ReplaceUserProductCategories;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserProductCategories;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class UserProductCategories : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapUserApi().MapGet("{id:guid}/product-categories", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<Guid>> result = await sender.Send(new GetUserProductCategoriesQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        });

        app.MapUserApi().MapPut("{id:guid}/product-categories", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new ReplaceUserProductCategoriesCommand(id, request.CategoryIds ?? []),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        });
    }

    internal sealed class Request
    {
        public IReadOnlyList<Guid>? CategoryIds { get; init; }
    }
}
