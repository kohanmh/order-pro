using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Application.Customers.Commands.Idempotency;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.UpdateCustomer;

internal sealed class UpdateCustomerCommandHandler(
    ICustomerCommandRepository customerRepository,
    IBusinessIdempotencyStore<CustomersWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<UpdateCustomerCommand>
{
    public async Task<Result> Handle(UpdateCustomerCommand request, CancellationToken cancellationToken)
    {
        if (!CustomersIdempotency.IsValidKey(request.IdempotencyKey))
        {
            return Result.Failure(CustomerErrors.IdempotencyKeyRequired);
        }

        BusinessIdempotencyRequest operation = CustomersIdempotency.Mutation(
            "customers.update-customer", request.IdempotencyKey,
            [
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
                request.RowVersion
            ]);

        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return reservation.Status == BusinessIdempotencyStatus.Replay
                    ? Result.Success()
                    : Result.Failure(CustomerErrors.IdempotencyConflict);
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

            Customer? customer = await customerRepository.GetByIdAsync(request.Id, token);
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

            idempotency.Complete(reservation, customer.Id, dateTimeProvider.UtcNow);
            return Result.Success();
        }

        return await CustomerWriteErrors.MapAsync(
            ct => transactions.ExecuteAsync(unitOfWork, StageAsync, TransactionIsolation.ReadCommitted,
                retryOnDeadlock: true, cancellationToken: ct),
            CustomerErrors.ConcurrencyConflict,
            cancellationToken: cancellationToken);
    }
}
