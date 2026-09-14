using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.UpdateCustomer;

internal sealed class UpdateCustomerCommandHandler(
    ICustomerRepository customerRepository,
    ICustomerCategoryRepository customerCategoryRepository,
    ICustomerMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateCustomerCommand>
{
    public async Task<Result> Handle(UpdateCustomerCommand request, CancellationToken cancellationToken)
    {
        Guid[] categoryIds = IdentifierNormalizer.Normalize(request.CategoryIds);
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
            string.Join(',', categoryIds),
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

        if (!await customerCategoryRepository.AreAllActiveAsync(categoryIds, cancellationToken))
        {
            return Result.Failure(CustomerErrors.InvalidCategories);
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

        Customer? customer = await customerRepository.GetForUpdateAsync(request.Id, cancellationToken);
        if (customer is null)
        {
            return Result.Failure(CustomerErrors.NotFound(request.Id));
        }

        customerRepository.SetOriginalRowVersion(customer, rowVersion);

        if (!string.IsNullOrWhiteSpace(request.Code))
        {
            customer.SetCode(request.Code);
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
            request.IsActive,
            dateTimeProvider.UtcNow);

        customer.ReplaceCategoryMemberships(categoryIds);

        receiptRepository.Insert(CustomerMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            customer.Id,
            dateTimeProvider.UtcNow));

        return await unitOfWork.SaveAsync(
            CustomerErrors.ConcurrencyConflict,
            CustomerErrors.CodeAlreadyExists(customer.Code),
            cancellationToken);
    }
}
