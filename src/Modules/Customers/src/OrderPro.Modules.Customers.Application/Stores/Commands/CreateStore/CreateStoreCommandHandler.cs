using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Application.Integrations.Ordering;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.CreateStore;

internal sealed class CreateStoreCommandHandler(
    ICustomerCommandRepository customerRepository,
    IStoreCommandRepository storeRepository,
    ICityCommandRepository cityRepository,
    IStoreCategoryCommandRepository storeCategoryRepository,
    IOrderingMethodsClient orderingMethodsClient,
    IBusinessIdempotency<CustomersWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<CreateStoreCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateStoreCommand request, CancellationToken cancellationToken)
    {
        Result keyValidation = idempotency.ValidateKey(request.IdempotencyKey);
        if (keyValidation.IsFailure)
        {
            return Result.Failure<Guid>(keyValidation.Error);
        }

        (IdempotencyExecution<CustomersWriteModule, Result<Guid>> operation, Guid[] categories, Guid[] payments, Guid[] deliveries) = CustomersOperations.CreateStore(request);

        async Task<IdempotencyPreparation<PreparedOperation>> PrepareAsync(IdempotencyPreparationContext _, CancellationToken ct)
        {
            if (!await customerRepository.ExistsUndeletedAsync(request.CustomerId, ct))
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

        async Task<Result<Guid>> ExecuteTransactionAsync(PreparedOperation _,
            IdempotencyReservedMutation<CustomersWriteModule, Result<Guid>> reserve, CancellationToken flowToken)
        {
            async Task<Result> StageAsync(CancellationToken stageToken) =>
                await reserve(async (scope, token) =>
                {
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
                    return Result.Success(store.Id);
                }, stageToken);

            Result result = await CustomerWriteErrors.MapAsync(
                ct => transactions.ExecuteAsync(unitOfWork, StageAsync, TransactionIsolation.ReadCommitted,
                    retryOnDeadlock: true, cancellationToken: ct),
                StoreErrors.ConcurrencyConflict,
                cancellationToken: flowToken);
            return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
        }

        return await idempotency.ExecuteAsync(operation, IdempotencyPreflightPlan<CustomersWriteModule, Result<Guid>>.Primary,
            PrepareAsync, ExecuteTransactionAsync, cancellationToken);
    }
}
