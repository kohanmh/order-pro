using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Application.Customers.Commands.Idempotency;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.AdjustCustomerCredit;

internal sealed class AdjustCustomerCreditCommandHandler(
    ICustomerCommandRepository customerRepository,
    IBusinessIdempotencyStore<CustomersWriteModule> idempotency,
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

    private async Task<Result> StageAsync(AdjustCustomerCreditCommand request, CancellationToken cancellationToken)
    {
        string key = request.IdempotencyKey.Trim();
        var operation = new BusinessIdempotencyRequest(
            new IdempotencyIdentity("customers.adjust-credit", "module", key),
            BusinessIdempotencyFingerprint.Compute(request.CustomerId, CustomersIdempotency.Normalize(Customer.NormalizeCredit(request.TargetBalance)),
                request.ActorUserId, request.Description.Trim()));
        BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation, cancellationToken);
        if (reservation.Status != BusinessIdempotencyStatus.Reserved)
        {
            return reservation.Status == BusinessIdempotencyStatus.Replay
                ? Result.Success()
                : Result.Failure(CustomerErrors.CreditIdempotencyConflict);
        }

        CustomerCreditLedger? replay = await customerRepository.GetLedgerByIdempotencyKeyAsync(key, cancellationToken);
        if (replay is not null)
        {
            if (!replay.MatchesAdjustment(request.CustomerId, request.TargetBalance, request.ActorUserId, request.Description))
            {
                return Result.Failure(CustomerErrors.CreditIdempotencyConflict);
            }

            idempotency.Complete(reservation, replay.Id, dateTimeProvider.UtcNow);
            return Result.Success();
        }

        Customer? customer = await customerRepository.GetWithCreditAsync(request.CustomerId, cancellationToken);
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

        idempotency.Complete(reservation, mutation.Value.Id, dateTimeProvider.UtcNow);
        return Result.Success();
    }
}
