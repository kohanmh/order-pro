using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.RestoreCustomer;

internal sealed class RestoreCustomerCommandHandler(
    ICustomerCommandRepository customerRepository,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork) : ICommandHandler<RestoreCustomerCommand>
{
    public async Task<Result> Handle(RestoreCustomerCommand request, CancellationToken cancellationToken)
    {
        Customer? customer = await customerRepository.GetByIdAsync(request.Id, cancellationToken);
        if (customer is null)
        {
            return Result.Failure(CustomerErrors.NotFound(request.Id));
        }

        Result restore = customer.Restore(dateTimeProvider.UtcNow);
        if (restore.IsFailure)
        {
            return restore;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
