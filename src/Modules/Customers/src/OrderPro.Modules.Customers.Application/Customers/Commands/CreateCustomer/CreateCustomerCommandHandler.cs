using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;

internal sealed class CreateCustomerCommandHandler(ICustomerRepository customerRepository, IUnitOfWork uow)
    : ICommandHandler<CreateCustomerCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
    {
        Result<Customer> result = Customer.Create(request.Name, request.FirstName, request.LastName);

        if (result.IsFailure)
        {
            return Result.Failure<Guid>(result.Error);
        }

        customerRepository.Insert(result.Value);

        await uow.SaveChangesAsync(cancellationToken);

        return result.Value.Id;
    }
}