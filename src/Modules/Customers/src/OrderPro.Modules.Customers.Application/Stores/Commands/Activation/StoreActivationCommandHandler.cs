using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.Activation;

internal sealed class StoreActivationCommandHandler(
    IStoreRepository storeRepository,
    ICustomerMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork)
    : ICommandHandler<StoreActivationCommand>
{
    public async Task<Result> Handle(
        StoreActivationCommand request,
        CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            request.StoreId,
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

        byte[] rowVersion;
        try
        {
            rowVersion = Convert.FromBase64String(request.RowVersion);
        }
        catch (FormatException)
        {
            return Result.Failure(StoreErrors.InvalidRowVersion);
        }

        Store? store = await storeRepository.GetForUpdateAsync(request.StoreId, cancellationToken);
        if (store is null)
        {
            return Result.Failure(StoreErrors.NotFound(request.StoreId));
        }

        storeRepository.SetOriginalRowVersion(store, rowVersion);

        Result activation = store.SetActive(request.IsActive, dateTimeProvider.UtcNow);
        if (activation.IsFailure)
        {
            return activation;
        }

        receiptRepository.Insert(CustomerMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            store.Id,
            dateTimeProvider.UtcNow));

        return await unitOfWork.SaveAsync(
            StoreErrors.ConcurrencyConflict,
            StoreErrors.CodeAlreadyExists,
            cancellationToken);
    }
}