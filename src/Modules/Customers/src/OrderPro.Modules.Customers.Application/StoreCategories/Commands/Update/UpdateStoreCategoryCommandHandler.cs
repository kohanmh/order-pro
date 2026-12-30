using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Customers.Identifiers;
using OrderPro.Modules.Customers.Application.Integrations.Ordering;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Commands.Update;

internal sealed class UpdateStoreCategoryCommandHandler(
    IStoreCategoryCommandRepository categoryRepository,
    IOrderingMethodsClient orderingMethodsClient,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<UpdateStoreCategoryCommand>
{
    public async Task<Result> Handle(UpdateStoreCategoryCommand request, CancellationToken cancellationToken)
    {
        if (!await categoryRepository.ExistsAsync(category => category.Id == request.Id, cancellationToken))
        {
            return Result.Failure(StoreCategoryErrors.NotFound(request.Id));
        }
        Result preflight = await CheckAsync(request, cancellationToken);
        if (preflight.IsFailure)
        {
            return preflight;
        }

        bool replaceMethods = request.AllowedPaymentMethodIds is not null || request.AllowedDeliveryMethodIds is not null;
        Guid[] payments = [], deliveries = [];
        if (replaceMethods)
        {
            payments = IdentifierNormalizer.Normalize(request.AllowedPaymentMethodIds);
            deliveries = IdentifierNormalizer.Normalize(request.AllowedDeliveryMethodIds);
            OrderingMethodValidationResult methods =
                await orderingMethodsClient.ValidateAsync(payments, deliveries, cancellationToken);
            if (!methods.Succeeded)
            {
                return Result.Failure(CustomerErrors.OrderingMethodsUnavailable);
            }
            if (!methods.PaymentValid)
            {
                return Result.Failure(CustomerErrors.InvalidPaymentMethods);
            }
            if (!methods.DeliveryValid)
            {
                return Result.Failure(CustomerErrors.InvalidDeliveryMethods);
            }
        }

        return await transactions.ExecuteAsync(unitOfWork, async ct =>
        {
            StoreCategory? category = await categoryRepository.GetByIdAsync(request.Id, ct);
            if (category is null)
            {
                return Result.Failure(StoreCategoryErrors.NotFound(request.Id));
            }
            Result checkedAgain = await CheckAsync(request, ct);
            if (checkedAgain.IsFailure)
            {
                return checkedAgain;
            }
            category.Update(request.Name, request.DiscountPercent, request.IsDefault, request.SortOrder);
            if (replaceMethods)
            {
                await categoryRepository.ReplaceMethodRestrictionsAsync(category.Id, payments, deliveries, ct);
            }
            return Result.Success();
        }, TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: cancellationToken);
    }

    private async Task<Result> CheckAsync(UpdateStoreCategoryCommand request, CancellationToken cancellationToken)
    {
        if (!await categoryRepository.IsNameUniqueAsync(request.Name, request.Id, cancellationToken))
        {
            return Result.Failure(StoreCategoryErrors.NameAlreadyExists(request.Name));
        }
        if (request.IsDefault && await categoryRepository.HasDefaultCategoryAsync(request.Id, cancellationToken))
        {
            return Result.Failure(StoreCategoryErrors.DefaultCategoryAlreadyExists);
        }
        return Result.Success();
    }
}
