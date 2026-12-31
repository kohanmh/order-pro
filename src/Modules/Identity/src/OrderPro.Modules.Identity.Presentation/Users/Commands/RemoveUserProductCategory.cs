using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Users.Commands.RemoveProductCategory;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class RemoveUserProductCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapUserApi().MapDelete("{id:guid}/product-categories/{categoryId:guid}", async (
            Guid id,
            Guid categoryId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new RemoveUserProductCategoryCommand(id, categoryId),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        });
    }
}
