using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.SetCustomerCreditLimit;

internal sealed class SetCustomerCreditLimitCommandHandler(
    ICustomerCommandRepository customerRepository,
    IBusinessIdempotency<CustomersWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<SetCustomerCreditLimitCommand>
{
    public async Task<Result> Handle(SetCustomerCreditLimitCommand request, CancellationToken cancellationToken)
    {
        if (!idempotency.IsValidKey(request.IdempotencyKey))
        {
            return Result.Failure(idempotency.KeyRequired);
        }

        BusinessIdempotencyRequest operation = idempotency.Prepare(CustomersOperations.Mutation(
            CustomersOperations.SetCustomerCreditLimit, request.IdempotencyKey,
            [
                request.CustomerId, request.CreditLimit, request.RowVersion
            ]));

        Task<Result> StageAsync(CancellationToken stageToken) =>
            idempotency.ExecuteAsync(operation, async token =>
            {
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
                return IdempotencyMutation.Completed(Result.Success(), customer.Id, dateTimeProvider.UtcNow);
            }, stageToken);

        return await CustomerWriteErrors.MapAsync(
            ct => transactions.ExecuteAsync(unitOfWork, StageAsync, TransactionIsolation.ReadCommitted,
                retryOnDeadlock: true, cancellationToken: ct),
            CustomerErrors.ConcurrencyConflict,
            cancellationToken: cancellationToken);
    }
}
