using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Application.Users.Commands.AssignProductCategory;

internal sealed class AssignUserProductCategoryCommandHandler(
    IUserRepository users,
    IUserProductCategoryRepository categories,
    IUnitOfWork unitOfWork) : ICommandHandler<AssignUserProductCategoryCommand>
{
    public async Task<Result> Handle(AssignUserProductCategoryCommand request, CancellationToken cancellationToken)
    {
        User? user = await users.GetAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure(UserErrors.NotFound(request.UserId));
        }

        if (await categories.ExistsAsync(request.UserId, request.CategoryId, cancellationToken))
        {
            return Result.Failure(UserErrors.ProductCategoryAlreadyAssigned);
        }

        categories.Add(UserProductCategory.Create(request.UserId, request.CategoryId));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
