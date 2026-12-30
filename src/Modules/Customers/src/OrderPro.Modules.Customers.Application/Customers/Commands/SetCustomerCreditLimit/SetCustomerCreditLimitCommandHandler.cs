using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.SetCustomerCreditLimit;

internal sealed class SetCustomerCreditLimitCommandHandler(
    ICustomerCommandRepository customerRepository,
    IBusinessIdempotency<CustomersWriteModule> idempotency,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<SetCustomerCreditLimitCommand>
{
    public async Task<Result> Handle(SetCustomerCreditLimitCommand request, CancellationToken cancellationToken)
    {
        Result keyValidation = idempotency.ValidateKey(request.IdempotencyKey);
        if (keyValidation.IsFailure)
        {
            return Result.Failure(keyValidation.Error);
        }

        IdempotencyExecution<CustomersWriteModule, Result> operation = CustomersOperations.SetCustomerCreditLimit(request);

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
                return Result.Success();
            }, stageToken);

        return await CustomerWriteErrors.MapAsync(
            ct => transactions.ExecuteAsync(unitOfWork, StageAsync, TransactionIsolation.ReadCommitted,
                retryOnDeadlock: true, cancellationToken: ct),
            CustomerErrors.ConcurrencyConflict,
            cancellationToken: cancellationToken);
    }
}
