using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.AdjustCustomerCredit;

internal sealed class AdjustCustomerCreditCommandHandler(
    ICustomerRepository customerRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<AdjustCustomerCreditCommand>
{
    public async Task<Result> Handle(AdjustCustomerCreditCommand request, CancellationToken cancellationToken)
    {
        string key = request.IdempotencyKey.Trim();
        CustomerCreditLedger? replay = await customerRepository.GetLedgerByIdempotencyKeyAsync(key, cancellationToken);
        if (replay is not null)
        {
            return replay.CustomerId == request.CustomerId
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

        if (mutation.IsFailure)
        {
            return Result.Failure(mutation.Error);
        }

        return await unitOfWork.SaveAsync(
            CustomerErrors.ConcurrencyConflict,
            CustomerErrors.CreditIdempotencyConflict,
            cancellationToken);
    }
}
