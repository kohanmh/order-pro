using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Users.Commands.AssignProductCategory;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class AssignUserProductCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapUserApi().MapPost("{id:guid}/product-categories", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new AssignUserProductCategoryCommand(id, request.CategoryIds ?? []),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        });
    }

    internal sealed class Request
    {
        public IReadOnlyList<Guid>? CategoryIds { get; init; }
    }
}
