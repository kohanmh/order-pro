using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.ReplaceUserAccess;

internal sealed class ReplaceUserAccessCommandHandler(
    ICustomerRepository customerRepository,
    IStoreRepository storeRepository,
    ICustomerAccessRepository accessRepository,
    ICustomerMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ReplaceUserAccessCommand, UserAccessResponse>
{
    public async Task<Result<UserAccessResponse>> Handle(
        ReplaceUserAccessCommand request,
        CancellationToken cancellationToken)
    {
        Guid[] customers = IdentifierNormalizer.Normalize(request.CustomerIds);
        Guid[] stores = IdentifierNormalizer.Normalize(request.StoreIds);
        string fingerprint = IdempotencyFingerprint.Compute(
            request.UserId,
            string.Join(',', customers),
            string.Join(',', stores));

        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (replay.Error is not null)
        {
            return Result.Failure<UserAccessResponse>(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            IReadOnlyList<Guid> customerIds = await accessRepository.GetCustomerIdsAsync(request.UserId, cancellationToken);
            IReadOnlyList<Guid> storeIds = await accessRepository.GetStoreIdsAsync(request.UserId, cancellationToken);
            return new UserAccessResponse(request.UserId, customerIds, storeIds);
        }

        if (!await customerRepository.ExistAllAsync(customers, cancellationToken))
        {
            return Result.Failure<UserAccessResponse>(CustomerErrors.InvalidCustomers);
        }

        IReadOnlyList<StoreCustomerLink> storeRows =
            await storeRepository.GetLinksAsync(stores, cancellationToken);

        if (storeRows.Count != stores.Length || storeRows.Any(x => !customers.Contains(x.CustomerId)))
        {
            return Result.Failure<UserAccessResponse>(CustomerErrors.InvalidStoreSelection);
        }

        await accessRepository.ReplaceAsync(request.UserId, customers, storeRows, cancellationToken);
        receiptRepository.Insert(CustomerMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            request.UserId,
            dateTimeProvider.UtcNow));

        Result saveResult = await unitOfWork.SaveAsync(
            CustomerErrors.ConcurrencyConflict,
            CustomerErrors.InvalidStoreSelection,
            cancellationToken);

        if (saveResult.IsFailure)
        {
            return Result.Failure<UserAccessResponse>(saveResult.Error);
        }

        return new UserAccessResponse(request.UserId, customers, stores);
    }
}
