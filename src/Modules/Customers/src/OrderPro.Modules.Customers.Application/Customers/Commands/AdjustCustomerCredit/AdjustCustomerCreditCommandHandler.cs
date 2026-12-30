using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using OrderPro.Modules.Customers.Application.Abstractions.Data;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.AdjustCustomerCredit;

internal sealed class AdjustCustomerCreditCommandHandler(
    ICustomerCommandRepository customerRepository,
    IBusinessIdempotency<CustomersWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<AdjustCustomerCreditCommand>
{
    public Task<Result> Handle(AdjustCustomerCreditCommand request, CancellationToken cancellationToken) =>
        CustomerWriteErrors.MapAsync(
            ct => transactions.ExecuteAsync(unitOfWork, token => StageAsync(request, token),
                TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: ct),
            CustomerErrors.ConcurrencyConflict,
            ("customers.CustomerCreditLedgers", "IX_CustomerCreditLedgers_IdempotencyKey"),
            CustomerErrors.CreditIdempotencyConflict,
            cancellationToken);

    private Task<Result> StageAsync(AdjustCustomerCreditCommand request, CancellationToken cancellationToken)
    {
        string key = request.IdempotencyKey.Trim();
        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeUntaggedJson(request.CustomerId,
            CustomersOperations.Normalize(Customer.NormalizeCredit(request.TargetBalance)), request.ActorUserId, request.Description.Trim());
        BusinessIdempotencyRequest operation = idempotency.Prepare(new IdempotencyOperation(CustomersOperations.AdjustCustomerCredit, key, fingerprint));
        return idempotency.ExecuteAsync(operation, async token =>
        {
            CustomerCreditLedger? replay = await customerRepository.GetLedgerByIdempotencyKeyAsync(key, token);
            if (replay is not null)
            {
                if (!replay.MatchesAdjustment(request.CustomerId, request.TargetBalance, request.ActorUserId, request.Description))
                {
                    return Result.Failure(CustomerErrors.CreditIdempotencyConflict);
                }

                return IdempotencyMutation.Completed(Result.Success(), replay.Id, dateTimeProvider.UtcNow);
            }

            Customer? customer = await customerRepository.GetWithCreditAsync(request.CustomerId, token);
            if (customer is null)
            {
                return Result.Failure(CustomerErrors.NotFound(request.CustomerId));
            }

            Result<CustomerCreditLedger> mutation = customer.ApplyCreditMutation(
                CreditChangeType.Adjust,
                request.TargetBalance,
                null,
                request.ActorUserId,
                request.Description,
                key,
                dateTimeProvider.UtcNow);

            if (mutation.IsFailure)
            {
                return Result.Failure(mutation.Error);
            }

            return IdempotencyMutation.Completed(Result.Success(), mutation.Value.Id, dateTimeProvider.UtcNow);
        }, cancellationToken);
    }
}
