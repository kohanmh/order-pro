using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.AdjustCustomerCredit;

internal sealed class AdjustCustomerCreditCommandHandler(
    ICustomerCommandRepository customerRepository,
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
        CustomerCreditLedger? replay = await customerRepository.GetLedgerByIdempotencyKeyAsync(key, cancellationToken);
        if (replay is not null)
        {
            return replay.MatchesAdjustment(request.CustomerId, request.TargetBalance, request.ActorUserId, request.Description)
                ? Result.Success()
                : Result.Failure(CustomerErrors.CreditIdempotencyConflict);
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

        return mutation.IsFailure ? Result.Failure(mutation.Error) : Result.Success();
    }
}
