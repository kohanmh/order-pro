using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Create;

internal sealed class CreateCustomerCategoryCommandHandler(
    ICustomerCategoryCommandRepository categoryRepository,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork) : ICommandHandler<CreateCustomerCategoryCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateCustomerCategoryCommand request, CancellationToken cancellationToken)
    {
        bool isSlugUnique = await categoryRepository.IsSlugUniqueAsync(Guid.Empty, request.Slug, cancellationToken);
        if (!isSlugUnique)
        {
            return Result.Failure<Guid>(CustomerCategoryErrors.SlugAlreadyExists(request.Slug));
        }
        var category = CustomerCategory.Create(
            request.Name,
            request.Slug,
            request.Description,
            request.Color,
            request.SortOrder,
            dateTimeProvider.UtcNow);

        categoryRepository.Add(category);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return category.Id;
    }
}
