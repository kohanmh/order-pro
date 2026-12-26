using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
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
    IBusinessIdempotencyStore<CustomersWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<CreateStoreCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateStoreCommand request, CancellationToken cancellationToken)
    {
        Guid[] categories = IdentifierNormalizer.Normalize(request.CategoryIds);
        Guid[] payments = IdentifierNormalizer.Normalize(request.AllowedPaymentMethodIds);
        Guid[] deliveries = IdentifierNormalizer.Normalize(request.AllowedDeliveryMethodIds);

        if (!CustomersIdempotency.IsValidKey(request.IdempotencyKey))
        {
            return Result.Failure<Guid>(CustomerErrors.IdempotencyKeyRequired);
        }

        BusinessIdempotencyRequest operation = CustomersIdempotency.Mutation(
            "customers.create-store", request.IdempotencyKey,
            [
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
                request.IsActive
            ], actor: request.ActorUserId);

        BusinessIdempotencyResult existing = await idempotency.InspectAsync(operation, cancellationToken);
        if (existing.Status != BusinessIdempotencyStatus.Available)
        {
            return CustomersIdempotency.Replay(existing);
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
            return committed.Status is BusinessIdempotencyStatus.Replay or BusinessIdempotencyStatus.Conflict
                ? CustomersIdempotency.Replay(committed)
                : Result.Failure<Guid>(orderingError);
        }

        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return CustomersIdempotency.Replay(reservation);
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
            await storeRepository.ReplaceMethodRestrictionsAsync(store.Id, payments, deliveries, token);

            idempotency.Complete(reservation, store.Id, dateTimeProvider.UtcNow);
            return Result.Success(store.Id);
        }

        Result result = await CustomerWriteErrors.MapAsync(
            ct => transactions.ExecuteAsync(unitOfWork, StageAsync, TransactionIsolation.ReadCommitted,
                retryOnDeadlock: true, cancellationToken: ct),
            StoreErrors.ConcurrencyConflict,
            cancellationToken: cancellationToken);
        return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
    }
}
