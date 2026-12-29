using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.CreateRegisteredCustomer;

internal sealed class CreateRegisteredCustomerCommandHandler(
    ICustomerCommandRepository customers,
    ICustomerAccessCommandRepository access,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions,
    IDateTimeProvider clock) : ICommandHandler<CreateRegisteredCustomerCommand>
{
    private static readonly Error RequiresReview = Error.Conflict(
        "Customers.RegistrationRequiresReview", "پرونده مشتری نیاز به بررسی دارد.");

    public Task<Result> Handle(CreateRegisteredCustomerCommand request, CancellationToken cancellationToken) =>
        CustomerWriteErrors.MapAsync(
            ct => transactions.ExecuteAsync(
                unitOfWork,
                token => CreateAsync(request, token),
                TransactionIsolation.Serializable,
                retryOnDeadlock: true,
                cancellationToken: ct),
            CustomerErrors.ConcurrencyConflict,
            CustomerWriteErrors.RegistrationCustomerId,
            CustomerErrors.ConcurrencyConflict,
            cancellationToken);

    private async Task<Result> CreateAsync(CreateRegisteredCustomerCommand request, CancellationToken cancellationToken)
    {
        if (!await customers.TryLockRegistrationAsync(cancellationToken))
        {
            return Result.Failure(CustomerErrors.ConcurrencyConflict);
        }

        if (await customers.ExistsUndeletedAsync(request.UserId, cancellationToken))
        {
            return await access.IsMemberAsync(request.UserId, request.UserId, cancellationToken)
                ? Result.Success()
                : Result.Failure(CustomerErrors.ConcurrencyConflict);
        }

        IReadOnlyList<Customer> matches = await customers.FindForRegistrationAsync(request.NationalCode, cancellationToken);
        if (matches.Count > 0)
        {
            if (matches is not [Customer { IsActive: true, IsDeleted: false } existing])
            {
                return Result.Failure(RequiresReview);
            }

            if (existing.Memberships.Any(member => member.UserId == request.UserId))
            {
                return Result.Success();
            }

            if (existing.Memberships.Count > 0)
            {
                return Result.Failure(RequiresReview);
            }

            await access.GrantMembershipAsync(request.UserId, existing.Id, cancellationToken);
            return Result.Success();
        }

        string firstName = request.FirstName.Trim();
        string lastName = request.LastName.Trim();
        Result<Customer> created = Customer.Create(
            request.UserId,
            $"{firstName} {lastName}".Trim(),
            "0",
            firstName,
            lastName,
            request.NationalCode,
            "0",
            string.Empty,
            request.Mobile,
            string.Empty,
            string.Empty,
            0,
            string.Empty,
            string.Empty,
            null,
            clock.UtcNow);

        if (created.IsFailure)
        {
            return Result.Failure(created.Error);
        }

        created.Value.GrantMembership(request.UserId);
        customers.Add(created.Value);
        return Result.Success();
    }
}
