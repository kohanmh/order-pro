using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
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
    IBusinessIdempotencyStore<CustomersWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<UpdateStoreCommand>
{
    public async Task<Result> Handle(UpdateStoreCommand request, CancellationToken cancellationToken)
    {
        Guid[] categories = IdentifierNormalizer.Normalize(request.CategoryIds);
        Guid[] payments = IdentifierNormalizer.Normalize(request.AllowedPaymentMethodIds);
        Guid[] deliveries = IdentifierNormalizer.Normalize(request.AllowedDeliveryMethodIds);

        if (!CustomersIdempotency.IsValidKey(request.IdempotencyKey))
        {
            return Result.Failure(CustomerErrors.IdempotencyKeyRequired);
        }

        BusinessIdempotencyRequest operation = CustomersIdempotency.Mutation(
            "customers.update-store", request.IdempotencyKey,
            [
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
                request.RowVersion
            ]);

        BusinessIdempotencyResult existing = await idempotency.InspectAsync(operation, cancellationToken);
        if (existing.Status != BusinessIdempotencyStatus.Available)
        {
            return existing.Status == BusinessIdempotencyStatus.Replay
                ? Result.Success()
                : Result.Failure(CustomerErrors.IdempotencyConflict);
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
        Error? orderingError = methods switch
        {
            { Succeeded: false } => CustomerErrors.OrderingMethodsUnavailable,
            { PaymentValid: false } => CustomerErrors.InvalidPaymentMethods,
            { DeliveryValid: false } => CustomerErrors.InvalidDeliveryMethods,
            _ => null
        };

        if (orderingError is not null)
        {
            BusinessIdempotencyResult committed = await idempotency.InspectAsync(operation, cancellationToken);
            return committed.Status switch
            {
                BusinessIdempotencyStatus.Replay => Result.Success(),
                BusinessIdempotencyStatus.Conflict => Result.Failure(CustomerErrors.IdempotencyConflict),
                _ => Result.Failure(orderingError)
            };
        }

        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return reservation.Status == BusinessIdempotencyStatus.Replay
                    ? Result.Success()
                    : Result.Failure(CustomerErrors.IdempotencyConflict);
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

            Store? store = await storeRepository.GetForUpdateAsync(request.Id, token);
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
            await storeRepository.ReplaceMethodRestrictionsAsync(store.Id, payments, deliveries, token);

            idempotency.Complete(reservation, store.Id, dateTimeProvider.UtcNow);
            return Result.Success();
        }

        return await CustomerWriteErrors.MapAsync(
            ct => transactions.ExecuteAsync(unitOfWork, StageAsync, TransactionIsolation.ReadCommitted,
                retryOnDeadlock: true, cancellationToken: ct),
            StoreErrors.ConcurrencyConflict,
            cancellationToken: cancellationToken);
    }
}
