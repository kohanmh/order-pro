using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Application.Customers.Commands.Idempotency;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.SetCustomerCreditLimit;

internal sealed class SetCustomerCreditLimitCommandHandler(
    ICustomerCommandRepository customerRepository,
    ICustomerMutationReceiptCommandRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork) : ICommandHandler<SetCustomerCreditLimitCommand>
{
    public async Task<Result> Handle(SetCustomerCreditLimitCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(request.CustomerId, request.CreditLimit, request.RowVersion);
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
            return Result.Failure(CustomerErrors.InvalidRowVersion);
        }

        Customer? customer = await customerRepository.GetByIdAsync(request.CustomerId, cancellationToken);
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

        receiptRepository.Insert(CustomerMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            customer.Id,
            dateTimeProvider.UtcNow));

        return await unitOfWork.SaveWithConcurrencyAsync(
            CustomerErrors.ConcurrencyConflict,
            cancellationToken: cancellationToken);
    }
}
