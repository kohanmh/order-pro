using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;

internal sealed class CreateCustomerCommandHandler(
    ICustomerRepository customerRepository,
    ICustomerCategoryRepository customerCategoryRepository,
    ICustomerMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork)
    : ICommandHandler<CreateCustomerCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
    {
        Guid[] categoryIds = IdentifierNormalizer.Normalize(request.CategoryIds);
        string fingerprint = IdempotencyFingerprint.Compute(
            request.Code?.ToUpperInvariant(),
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
            request.CreditLimit,
            string.Join(',', categoryIds),
            request.IsActive);

        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (replay.Error is not null)
        {
            return Result.Failure<Guid>(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            return replay.ResourceId;
        }

        if (!await customerCategoryRepository.AreAllActiveAsync(categoryIds, cancellationToken))
        {
            return Result.Failure<Guid>(CustomerErrors.InvalidCategories);
        }

        Result<Customer> createResult = Customer.Create(
            request.Name,
            request.Code,
            request.FirstName ?? string.Empty,
            request.LastName ?? string.Empty,
            request.NationalCode ?? string.Empty,
            request.EconomicCode ?? string.Empty,
            request.RegistrationNumber ?? string.Empty,
            request.Phone ?? string.Empty,
            request.Address ?? string.Empty,
            request.PostalCode ?? string.Empty,
            request.CreditLimit,request.OutSourceID,request.OutSourceStatusID,request.OutSourceCompanyID,
            dateTimeProvider.UtcNow);

        if (createResult.IsFailure)
        {
            return Result.Failure<Guid>(createResult.Error);
        }

        Customer customer = createResult.Value;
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

        customer.GrantMembership(request.ActorUserId);
        customer.ReplaceCategoryMemberships(categoryIds);

        if (await customerRepository.IsCodeTakenAsync(customer.Code, null, cancellationToken))
        {
            return Result.Failure<Guid>(CustomerErrors.CodeAlreadyExists(customer.Code));
        }

        customerRepository.Insert(customer);
        receiptRepository.Insert(CustomerMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            customer.Id,
            dateTimeProvider.UtcNow));
        if (!request.IsActive)
        {
            return Guid.Empty;
        }
        Result saveResult = await unitOfWork.SaveAsync(
            CustomerErrors.ConcurrencyConflict,
            CustomerErrors.CodeAlreadyExists(customer.Code),
            cancellationToken);

        return saveResult.IsFailure ? Result.Failure<Guid>(saveResult.Error) : customer.Id;
    }
}
