using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Application.Customers.Commands.Idempotency;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.SetCustomerCreditLimit;

internal sealed class SetCustomerCreditLimitCommandHandler(
    ICustomerCommandRepository customerRepository,
    IBusinessIdempotencyStore<CustomersWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<SetCustomerCreditLimitCommand>
{
    public async Task<Result> Handle(SetCustomerCreditLimitCommand request, CancellationToken cancellationToken)
    {
        if (!CustomersIdempotency.IsValidKey(request.IdempotencyKey))
        {
            return Result.Failure(CustomerErrors.IdempotencyKeyRequired);
        }

        BusinessIdempotencyRequest operation = CustomersIdempotency.Mutation(
            "customers.set-credit-limit", request.IdempotencyKey,
            [
                request.CustomerId, request.CreditLimit, request.RowVersion
            ]);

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
                return Result.Failure(CustomerErrors.InvalidRowVersion);
            }

            Customer? customer = await customerRepository.GetByIdAsync(request.CustomerId, token);
            if (customer is null)
            {
                return Result.Failure(CustomerErrors.NotFound(request.CustomerId));
            }

            customerRepository.SetOriginalRowVersion(customer, rowVersion);
            Result limitResult = customer.SetCreditLimit(request.CreditLimit);
            if (limitResult.IsFailure)
            {
                return limitResult;
            }

            idempotency.Complete(reservation, customer.Id, dateTimeProvider.UtcNow);
            return Result.Success();
        }

        return await CustomerWriteErrors.MapAsync(
            ct => transactions.ExecuteAsync(unitOfWork, StageAsync, TransactionIsolation.ReadCommitted,
                retryOnDeadlock: true, cancellationToken: ct),
            CustomerErrors.ConcurrencyConflict,
            cancellationToken: cancellationToken);
    }
}
