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

namespace OrderPro.Modules.Customers.Application.Stores.Commands.UpdateStore;

internal sealed class UpdateStoreCommandHandler(
    IStoreCommandRepository storeRepository,
    ICustomerCommandRepository customerRepository,
    ICityCommandRepository cityRepository,
    IStoreCategoryCommandRepository storeCategoryRepository,
    IOrderingMethodsClient orderingMethodsClient,
    ICustomerMutationReceiptCommandRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork) : ICommandHandler<UpdateStoreCommand>
{
    public async Task<Result> Handle(UpdateStoreCommand request, CancellationToken cancellationToken)
    {
        Guid[] categories = IdentifierNormalizer.Normalize(request.CategoryIds);
        Guid[] payments = IdentifierNormalizer.Normalize(request.AllowedPaymentMethodIds);
        Guid[] deliveries = IdentifierNormalizer.Normalize(request.AllowedDeliveryMethodIds);

        string fingerprint = IdempotencyFingerprint.Compute(
            request.Id,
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
            request.IsActive,
            request.RowVersion);

        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (replay.Error is not null)
        {
            return Result.Failure(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            return Result.Success();
        }

        if (request.CustomerId is Guid customerId &&
            !await customerRepository.ExistsUndeletedAsync(customerId, cancellationToken))
        {
            return Result.Failure(StoreErrors.CustomerNotFound);
        }

        if (request.CityId is not null && !await cityRepository.ExistsAsync(entity => entity.Id == request.CityId.Value, cancellationToken))
        {
            return Result.Failure(StoreErrors.CityNotFound);
        }

        if (!await storeCategoryRepository.ExistAllAsync(categories, cancellationToken))
        {
            return Result.Failure(StoreErrors.InvalidCategories);
        }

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

        byte[] rowVersion;
        try
        {
            rowVersion = Convert.FromBase64String(request.RowVersion);
        }
        catch (FormatException)
        {
            return Result.Failure(StoreErrors.InvalidRowVersion);
        }

        Store? store = await storeRepository.GetForUpdateAsync(request.Id, cancellationToken);
        if (store is null)
        {
            return Result.Failure(StoreErrors.NotFound(request.Id));
        }

        storeRepository.SetOriginalRowVersion(store, rowVersion);

        if (request.CustomerId is Guid nextCustomerId)
        {
            Result assigned = store.AssignCustomer(nextCustomerId);
            if (assigned.IsFailure)
            {
                return assigned;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.Name) && !string.IsNullOrWhiteSpace(request.Code))
        {
            store.UpdateIdentity(request.Name, request.Code);
        }
        else if (!string.IsNullOrWhiteSpace(request.Name))
        {
            store.UpdateIdentity(request.Name, store.Code);
        }
        else if (!string.IsNullOrWhiteSpace(request.Code))
        {
            store.UpdateIdentity(store.Name, request.Code);
        }

        // Explicit null / empty from the client clears optional fields (omit is not used on this full PUT).
        Result configureResult = store.Configure(
            request.Phone ?? string.Empty,
            request.Fax,
            request.Address ?? string.Empty,
            request.PostalCode ?? string.Empty,
            request.Latitude,
            request.Longitude,
            request.CityId,
            request.TagCode ?? string.Empty,
            request.NfcTagUid ?? string.Empty,
            request.VisitQrCode ?? string.Empty,
            request.Description ?? string.Empty,
            store.RoleCode,
            request.DiscountPercent,
            request.IsActive,
            dateTimeProvider.UtcNow);

        if (configureResult.IsFailure)
        {
            return configureResult;
        }

        storeRepository.ReplaceCategories(store, categories);
        await storeRepository.ReplaceMethodRestrictionsAsync(store.Id, payments, deliveries, cancellationToken);

        receiptRepository.Insert(CustomerMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            store.Id,
            dateTimeProvider.UtcNow));

        return await unitOfWork.SaveWithConcurrencyAsync(
            StoreErrors.ConcurrencyConflict,
            cancellationToken: cancellationToken);
    }
}
