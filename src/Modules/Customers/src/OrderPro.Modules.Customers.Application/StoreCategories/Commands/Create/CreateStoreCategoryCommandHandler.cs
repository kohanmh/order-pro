using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Customers.Identifiers;
using OrderPro.Modules.Customers.Application.Integrations.Ordering;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Commands.Create;

internal sealed class CreateStoreCategoryCommandHandler(
    IStoreCategoryCommandRepository categoryRepository,
    IOrderingMethodsClient orderingMethodsClient,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<CreateStoreCategoryCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateStoreCategoryCommand request, CancellationToken cancellationToken)
    {
        Result preflight = await CheckAsync(request, cancellationToken);
        if (preflight.IsFailure)
        {
            return Result.Failure<Guid>(preflight.Error);
        }

        Guid[] payments = IdentifierNormalizer.Normalize(request.AllowedPaymentMethodIds);
        Guid[] deliveries = IdentifierNormalizer.Normalize(request.AllowedDeliveryMethodIds);
        OrderingMethodValidationResult methods =
            await orderingMethodsClient.ValidateAsync(payments, deliveries, cancellationToken);
        if (!methods.Succeeded)
        {
            return Result.Failure<Guid>(CustomerErrors.OrderingMethodsUnavailable);
        }
        if (!methods.PaymentValid)
        {
            return Result.Failure<Guid>(CustomerErrors.InvalidPaymentMethods);
        }
        if (!methods.DeliveryValid)
        {
            return Result.Failure<Guid>(CustomerErrors.InvalidDeliveryMethods);
        }

        Result result = await transactions.ExecuteAsync(unitOfWork, async ct =>
        {
            Result checkedAgain = await CheckAsync(request, ct);
            if (checkedAgain.IsFailure)
            {
                return checkedAgain;
            }
            var storeCategory = StoreCategory.Create(request.Name, request.DiscountPercent, request.IsDefault, request.SortOrder);
            categoryRepository.Add(storeCategory);
            await categoryRepository.ReplaceMethodRestrictionsAsync(storeCategory.Id, payments, deliveries, ct);
            return Result.Success(storeCategory.Id);
        }, TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: cancellationToken);
        return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
    }

    private async Task<Result> CheckAsync(CreateStoreCategoryCommand request, CancellationToken cancellationToken)
    {
        if (!await categoryRepository.IsNameUniqueAsync(request.Name, Guid.Empty, cancellationToken))
        {
            return Result.Failure(StoreCategoryErrors.NameAlreadyExists(request.Name));
        }
        if (request.IsDefault && await categoryRepository.HasDefaultCategoryAsync(Guid.Empty, cancellationToken))
        {
            return Result.Failure(StoreCategoryErrors.DefaultCategoryAlreadyExists);
        }
        return Result.Success();
    }
}
