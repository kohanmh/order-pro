using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Application.Abstractions.Data;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Create;

internal sealed class CreateCustomerCategoryCommandHandler(
    ICustomerCategoryCommandRepository categoryRepository,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<CreateCustomerCategoryCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateCustomerCategoryCommand request, CancellationToken cancellationToken)
    {
        Result result = await transactions.ExecuteAsync(unitOfWork, async ct => await StageAsync(request, ct),
            TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: cancellationToken);
        return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
    }

    private async Task<Result<Guid>> StageAsync(CreateCustomerCategoryCommand request, CancellationToken cancellationToken)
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

        return category.Id;
    }
}
