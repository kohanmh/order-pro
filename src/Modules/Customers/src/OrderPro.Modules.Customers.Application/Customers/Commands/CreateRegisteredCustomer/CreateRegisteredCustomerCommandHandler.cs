using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.CreateRegisteredCustomer;

internal sealed class CreateRegisteredCustomerCommandHandler(
    ICustomerRepository customers,
    ICustomerAccessRepository access,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<CreateRegisteredCustomerCommand>
{
    private static readonly Error RequiresReview = Error.Conflict(
        "Customers.RegistrationRequiresReview", "پرونده مشتری نیاز به بررسی دارد.");

    public Task<Result> Handle(CreateRegisteredCustomerCommand request, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteRegistrationAsync(
            ct => CreateAsync(request, ct), CustomerErrors.ConcurrencyConflict, cancellationToken);

    private async Task<Result> CreateAsync(CreateRegisteredCustomerCommand request, CancellationToken cancellationToken)
    {
        await customers.LockAsync(request.UserId, cancellationToken);
        unitOfWork.ClearChanges();
        if (await customers.ExistsAsync(request.UserId, cancellationToken))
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

            await customers.LockAsync(existing.Id, cancellationToken);
            unitOfWork.ClearChanges();
            Customer? locked = await customers.GetForUpdateAsync(existing.Id, cancellationToken);
            if (locked is not { IsActive: true, IsDeleted: false })
            {
                return Result.Failure(RequiresReview);
            }

            if (locked.Memberships.Any(member => member.UserId == request.UserId))
            {
                return Result.Success();
            }

            if (locked.Memberships.Count > 0)
            {
                return Result.Failure(RequiresReview);
            }

            await access.GrantMembershipAsync(request.UserId, locked.Id, cancellationToken);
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
        customers.Insert(created.Value);
        return Result.Success();
    }
}
