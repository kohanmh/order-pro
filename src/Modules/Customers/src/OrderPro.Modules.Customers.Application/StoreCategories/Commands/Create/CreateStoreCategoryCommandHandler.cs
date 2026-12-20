using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Application.Customers.Identifiers;
using OrderPro.Modules.Customers.Application.Integrations.Ordering;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Commands.Create;

internal sealed class CreateStoreCategoryCommandHandler(
    IStoreCategoryCommandRepository categoryRepository,
    IOrderingMethodsClient orderingMethodsClient,
    ICustomersUnitOfWork unitOfWork) : ICommandHandler<CreateStoreCategoryCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateStoreCategoryCommand request, CancellationToken cancellationToken)
    {
        bool isNameUnique = await categoryRepository.IsNameUniqueAsync(request.Name, Guid.Empty, cancellationToken);
        if (!isNameUnique)
        {
            return Result.Failure<Guid>(StoreCategoryErrors.NameAlreadyExists(request.Name));
        }

        if (request.IsDefault)
        {
            bool hasDefault = await categoryRepository.HasDefaultCategoryAsync(Guid.Empty, cancellationToken);
            if (hasDefault)
            {
                return Result.Failure<Guid>(StoreCategoryErrors.DefaultCategoryAlreadyExists);
            }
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

        var storeCategory = StoreCategory.Create(
            request.Name,
            request.DiscountPercent,
            request.IsDefault,
            request.SortOrder);

        categoryRepository.Add(storeCategory);
        await categoryRepository.ReplaceMethodRestrictionsAsync(
            storeCategory.Id,
            payments,
            deliveries,
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return storeCategory.Id;
    }
}
