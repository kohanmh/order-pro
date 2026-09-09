
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.CustomerCategories;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Update;



internal sealed class UpdateCustomerCategoryCommandHandler(
    ICustomerCategoryRepository categoryRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateCustomerCategoryCommand>
{
    public async Task<Result> Handle(UpdateCustomerCategoryCommand request, CancellationToken cancellationToken)
    {
        CustomerCategory category = await categoryRepository.GetAsync(request.Id, cancellationToken);

        if (category is null)
        {
            return Result.Failure(CustomerCategoryErrors.NotFound(request.Id));
        }

        bool isSlugUnique = await categoryRepository.IsSlugUniqueAsync(
            request.Id,
            request.Slug,
            cancellationToken);

        if (!isSlugUnique)
        {
            return Result.Failure(CustomerCategoryErrors.SlugAlreadyExists(request.Slug));
        }

        category.Update(
            request.Name,
            request.Slug,
            request.Description,
            request.Color,
            request.SortOrder);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}