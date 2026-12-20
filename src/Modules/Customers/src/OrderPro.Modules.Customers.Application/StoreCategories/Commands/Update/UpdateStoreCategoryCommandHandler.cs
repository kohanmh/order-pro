using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Application.Customers.Identifiers;
using OrderPro.Modules.Customers.Application.Integrations.Ordering;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Commands.Update;

internal sealed class UpdateStoreCategoryCommandHandler(
    IStoreCategoryCommandRepository categoryRepository,
    IOrderingMethodsClient orderingMethodsClient,
    ICustomersUnitOfWork unitOfWork) : ICommandHandler<UpdateStoreCategoryCommand>
{
    public async Task<Result> Handle(UpdateStoreCategoryCommand request, CancellationToken cancellationToken)
    {
        StoreCategory? category = await categoryRepository.GetByIdAsync(request.Id, cancellationToken);
        if (category is null)
        {
            return Result.Failure(StoreCategoryErrors.NotFound(request.Id));
        }

        bool isNameUnique = await categoryRepository.IsNameUniqueAsync(request.Name, request.Id, cancellationToken);
        if (!isNameUnique)
        {
            return Result.Failure(StoreCategoryErrors.NameAlreadyExists(request.Name));
        }

        if (request.IsDefault)
        {
            bool hasDefault = await categoryRepository.HasDefaultCategoryAsync(request.Id, cancellationToken);
            if (hasDefault)
            {
                return Result.Failure(StoreCategoryErrors.DefaultCategoryAlreadyExists);
            }
        }

        category.Update(request.Name, request.DiscountPercent, request.IsDefault, request.SortOrder);

        if (request.AllowedPaymentMethodIds is not null || request.AllowedDeliveryMethodIds is not null)
        {
            Guid[] payments = IdentifierNormalizer.Normalize(request.AllowedPaymentMethodIds);
            Guid[] deliveries = IdentifierNormalizer.Normalize(request.AllowedDeliveryMethodIds);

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

            await categoryRepository.ReplaceMethodRestrictionsAsync(
                category.Id,
                payments,
                deliveries,
                cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
