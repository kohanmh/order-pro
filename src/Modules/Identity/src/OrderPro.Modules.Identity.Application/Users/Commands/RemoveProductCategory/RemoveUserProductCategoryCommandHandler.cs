using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.UserProductCategories;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;

namespace OrderPro.Modules.Identity.Application.Users.Commands.RemoveProductCategory;

internal sealed class RemoveUserProductCategoryCommandHandler(
    IUserCommandRepository users,
    IUserProductCategoryCommandRepository categories,
    IUnitOfWork unitOfWork) : ICommandHandler<RemoveUserProductCategoryCommand>
{
    public async Task<Result> Handle(RemoveUserProductCategoryCommand request, CancellationToken cancellationToken)
    {
        User? user = await users.GetByIdAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure(UserErrors.NotFound(request.UserId));
        }

        if (!await categories.ExistsAsync(request.UserId, request.CategoryId, cancellationToken))
        {
            return Result.Failure(UserErrors.ProductCategoryNotAssigned);
        }

        await categories.RemoveAsync(request.UserId, request.CategoryId, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
