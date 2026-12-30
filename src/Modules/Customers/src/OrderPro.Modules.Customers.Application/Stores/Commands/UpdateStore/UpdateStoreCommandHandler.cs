using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Application.Integrations.Ordering;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.UpdateStore;

internal sealed class UpdateStoreCommandHandler(
    IStoreCommandRepository storeRepository,
    ICustomerCommandRepository customerRepository,
    ICityCommandRepository cityRepository,
    IStoreCategoryCommandRepository storeCategoryRepository,
    IOrderingMethodsClient orderingMethodsClient,
    IBusinessIdempotency<CustomersWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<UpdateStoreCommand>
{
    public async Task<Result> Handle(UpdateStoreCommand request, CancellationToken cancellationToken)
    {
        Result keyValidation = idempotency.ValidateKey(request.IdempotencyKey);
        if (keyValidation.IsFailure)
        {
            return Result.Failure(keyValidation.Error);
        }

        (IdempotencyExecution<CustomersWriteModule, Result> operation, Guid[] categories, Guid[] payments, Guid[] deliveries) = CustomersOperations.UpdateStore(request);

        async Task<IdempotencyPreparation<PreparedOperation>> PrepareAsync(IdempotencyPreparationContext _, CancellationToken ct)
        {
            if (request.CustomerId is Guid customerId &&
                !await customerRepository.ExistsUndeletedAsync(customerId, ct))
            {
                return IdempotencyPreparation<PreparedOperation>.Reject(StoreErrors.CustomerNotFound);
            }

            if (request.CityId is not null && !await cityRepository.ExistsAsync(entity => entity.Id == request.CityId.Value, ct))
            {
                return IdempotencyPreparation<PreparedOperation>.Reject(StoreErrors.CityNotFound);
            }

            if (!await storeCategoryRepository.ExistAllAsync(categories, ct))
            {
                return IdempotencyPreparation<PreparedOperation>.Reject(StoreErrors.InvalidCategories);
            }

            OrderingMethodValidationResult methods =
                await orderingMethodsClient.ValidateAsync(payments, deliveries, ct);
            Error? orderingError = methods switch
            {
                { Succeeded: false } => CustomerErrors.OrderingMethodsUnavailable,
                { PaymentValid: false } => CustomerErrors.InvalidPaymentMethods,
                { DeliveryValid: false } => CustomerErrors.InvalidDeliveryMethods,
                _ => null
            };

            if (orderingError is not null)
            {
                return CustomersPreflight.OrderingFailure<PreparedOperation>(orderingError);
            }
            return IdempotencyPreparation<PreparedOperation>.Ready(new PreparedOperation());
        }

        async Task<Result> ExecuteTransactionAsync(PreparedOperation _,
            IdempotencyReservedMutation<CustomersWriteModule, Result> reserve, CancellationToken flowToken)
        {
            Task<Result> StageAsync(CancellationToken stageToken) =>
                reserve(async (scope, token) =>
                {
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
                    return Result.Success();
                }, stageToken);

            return await CustomerWriteErrors.MapAsync(
                ct => transactions.ExecuteAsync(unitOfWork, StageAsync, TransactionIsolation.ReadCommitted,
                    retryOnDeadlock: true, cancellationToken: ct),
                StoreErrors.ConcurrencyConflict,
                cancellationToken: flowToken);
        }

        return await idempotency.ExecuteAsync(operation, IdempotencyPreflightPlan<CustomersWriteModule, Result>.Primary,
            PrepareAsync, ExecuteTransactionAsync, cancellationToken);
    }
}
