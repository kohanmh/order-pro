using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.UserProductCategories;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;

namespace OrderPro.Modules.Identity.Application.Users.Commands.AssignProductCategory;

internal sealed class AssignUserProductCategoryCommandHandler(
    IUserRepository users,
    IUserProductCategoryRepository categories,
    IUnitOfWork unitOfWork) : ICommandHandler<AssignUserProductCategoryCommand>
{
    public async Task<Result> Handle(AssignUserProductCategoryCommand request, CancellationToken cancellationToken)
    {
        Guid[] categoryIds = (request.CategoryIds ?? [])
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();

        if (categoryIds.Length == 0)
        {
            return Result.Failure(UserErrors.InvalidProductCategories);
        }

        User? user = await users.GetAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure(UserErrors.NotFound(request.UserId));
        }

        var assigned = (await categories.GetCategoryIdsAsync(request.UserId, cancellationToken)).ToHashSet();

        foreach (Guid categoryId in categoryIds)
        {
            if (assigned.Add(categoryId))
            {
                categories.Add(UserProductCategory.Create(request.UserId, categoryId));
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
