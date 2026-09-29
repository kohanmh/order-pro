using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Application.Users.Commands.ReplaceUserProductCategories;

internal sealed class ReplaceUserProductCategoriesCommandHandler(
    IUserRepository users,
    IUserProductCategoryRepository categories,
    IUnitOfWork unitOfWork) : ICommandHandler<ReplaceUserProductCategoriesCommand>
{
    public async Task<Result> Handle(ReplaceUserProductCategoriesCommand request, CancellationToken cancellationToken)
    {
        User? user = await users.GetAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure(UserErrors.NotFound(request.UserId));
        }

        await categories.ReplaceAsync(request.UserId, request.CategoryIds, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
