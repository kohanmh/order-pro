using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Application.Customers.Commands.Idempotency;
using OrderPro.Modules.Customers.Application.Customers.Identifiers;
using OrderPro.Modules.Customers.Application.Integrations.Ordering;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.CreateStore;

internal sealed class CreateStoreCommandHandler(
    ICustomerCommandRepository customerRepository,
    IStoreCommandRepository storeRepository,
    ICityCommandRepository cityRepository,
    IStoreCategoryCommandRepository storeCategoryRepository,
    IOrderingMethodsClient orderingMethodsClient,
    ICustomerMutationReceiptCommandRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork) : ICommandHandler<CreateStoreCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateStoreCommand request, CancellationToken cancellationToken)
    {
        Guid[] categories = IdentifierNormalizer.Normalize(request.CategoryIds);
        Guid[] payments = IdentifierNormalizer.Normalize(request.AllowedPaymentMethodIds);
        Guid[] deliveries = IdentifierNormalizer.Normalize(request.AllowedDeliveryMethodIds);

        string fingerprint = IdempotencyFingerprint.Compute(
            request.CustomerId,
            request.Name,
            request.Code,
            request.Phone,
            request.Fax,
            request.Address,
            request.PostalCode,
            request.Latitude,
            request.Longitude,
            request.CityId,
            request.TagCode,
            request.NfcTagUid,
            request.VisitQrCode,
            request.Description,
            request.DiscountPercent,
            string.Join(',', categories),
            string.Join(',', payments),
            string.Join(',', deliveries),
            request.IsActive);

        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (replay.Error is not null)
        {
            return Result.Failure<Guid>(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            return replay.ResourceId;
        }

        if (!await customerRepository.ExistsUndeletedAsync(request.CustomerId, cancellationToken))
        {
            return Result.Failure<Guid>(StoreErrors.CustomerNotFound);
        }

        if (request.CityId is not null && !await cityRepository.ExistsAsync(entity => entity.Id == request.CityId.Value, cancellationToken))
        {
            return Result.Failure<Guid>(StoreErrors.CityNotFound);
        }

        if (!await storeCategoryRepository.ExistAllAsync(categories, cancellationToken))
        {
            return Result.Failure<Guid>(StoreErrors.InvalidCategories);
        }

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

        Result<Store> createResult = Store.Create(
            request.CustomerId,
            request.Name,
            request.Code,
            dateTimeProvider.UtcNow,
            request.Phone,
            request.Address,
            request.PostalCode,
            request.TagCode,
            request.NfcTagUid,
            request.VisitQrCode,
            request.CityId,
            request.Fax,
            request.Latitude,
            request.Longitude,
            request.Description,
            roleCode: null,
            discountPercent: request.DiscountPercent,
            isActive: request.IsActive);

        if (createResult.IsFailure)
        {
            return Result.Failure<Guid>(createResult.Error);
        }

        Store store = createResult.Value;
        store.ReplaceCategories(categories);
        storeRepository.Add(store);
        await storeRepository.ReplaceMethodRestrictionsAsync(store.Id, payments, deliveries, cancellationToken);

        receiptRepository.Insert(CustomerMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            store.Id,
            dateTimeProvider.UtcNow));

        Result saveResult = await unitOfWork.SaveWithConcurrencyAsync(
            StoreErrors.ConcurrencyConflict,
            cancellationToken: cancellationToken);

        return saveResult.IsFailure ? Result.Failure<Guid>(saveResult.Error) : store.Id;
    }
}
