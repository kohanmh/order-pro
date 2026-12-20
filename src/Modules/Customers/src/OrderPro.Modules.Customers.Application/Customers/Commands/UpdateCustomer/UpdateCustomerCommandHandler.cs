using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Application.Customers.Commands.Idempotency;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.UpdateCustomer;

internal sealed class UpdateCustomerCommandHandler(
    ICustomerCommandRepository customerRepository,
    ICustomerMutationReceiptCommandRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork) : ICommandHandler<UpdateCustomerCommand>
{
    public async Task<Result> Handle(UpdateCustomerCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            request.Id,
            request.Code,
            request.Name,
            request.FirstName,
            request.LastName,
            request.NationalCode,
            request.EconomicCode,
            request.RegistrationNumber,
            request.Phone,
            request.Address,
            request.PostalCode,
            request.OutSourceID,
            request.OutSourceStatusID,
            request.OutSourceCompanyID,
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
            return Result.Failure(CustomerErrors.InvalidRowVersion);
        }

        Customer? customer = await customerRepository.GetByIdAsync(request.Id, cancellationToken);
        if (customer is null)
        {
            return Result.Failure(CustomerErrors.NotFound(request.Id));
        }

        customerRepository.SetOriginalRowVersion(customer, rowVersion);

        if (!string.IsNullOrWhiteSpace(request.Code))
        {
            Result codeResult = customer.SetCode(request.Code);
            if (codeResult.IsFailure)
            {
                return codeResult;
            }
        }

        customer.UpdateProfile(
            request.Name,
            request.FirstName,
            request.LastName,
            request.NationalCode,
            request.EconomicCode,
            request.RegistrationNumber,
            request.Phone,
            request.Address,
            request.PostalCode,
            request.OutSourceID,
            request.OutSourceStatusID,
            request.OutSourceCompanyID,
            request.IsActive,
            dateTimeProvider.UtcNow);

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
