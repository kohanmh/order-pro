using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Application.Customers.Commands.Idempotency;
using OrderPro.Modules.Customers.Application.Customers.Identifiers;
using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Idempotency;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;

internal sealed class CreateCustomerCommandHandler(
    ICustomerCommandRepository customerRepository,
    ICustomerCategoryCommandRepository customerCategoryRepository,
    IBusinessIdempotencyStore<CustomersWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions)
    : ICommandHandler<CreateCustomerCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
    {
        Guid[] categoryIds = IdentifierNormalizer.Normalize(request.CategoryIds);
        if (!CustomersIdempotency.IsValidKey(request.IdempotencyKey))
        {
            return Result.Failure<Guid>(CustomerErrors.IdempotencyKeyRequired);
        }

        BusinessIdempotencyRequest operation = CustomersIdempotency.Mutation(
            "customers.create-customer", request.IdempotencyKey,
            [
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
                request.IsActive
            ], actor: request.ActorUserId);

        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return CustomersIdempotency.Replay(reservation);
            }

            if (!await customerCategoryRepository.AreAllActiveAsync(categoryIds, token))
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

            if (await customerRepository.IsCodeTakenAsync(customer.Code, null, token))
            {
                return Result.Failure<Guid>(CustomerErrors.CodeAlreadyExists(customer.Code));
            }

            customerRepository.Add(customer);

            idempotency.Complete(reservation, customer.Id, dateTimeProvider.UtcNow);
            return Result.Success(customer.Id);
        }

        Result result = await CustomerWriteErrors.MapAsync(
            ct => transactions.ExecuteAsync(unitOfWork, StageAsync, TransactionIsolation.ReadCommitted,
                retryOnDeadlock: true, cancellationToken: ct),
            CustomerErrors.ConcurrencyConflict,
            cancellationToken: cancellationToken);
        return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
    }
}
