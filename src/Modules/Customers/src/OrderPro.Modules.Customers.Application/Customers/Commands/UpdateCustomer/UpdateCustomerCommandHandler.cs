using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.UpdateCustomer;

internal sealed class UpdateCustomerCommandHandler(
    ICustomerCommandRepository customerRepository,
    IBusinessIdempotency<CustomersWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions) : ICommandHandler<UpdateCustomerCommand>
{
    public async Task<Result> Handle(UpdateCustomerCommand request, CancellationToken cancellationToken)
    {
        if (!idempotency.IsValidKey(request.IdempotencyKey))
        {
            return Result.Failure(idempotency.KeyRequired);
        }

        BusinessIdempotencyRequest operation = idempotency.Prepare(CustomersIdempotencyPolicy.Mutation(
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
            ]));

        Task<Result> StageAsync(CancellationToken stageToken) =>
            idempotency.ExecuteAsync(operation, async token =>
            {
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
                return IdempotencyMutation.Completed(Result.Success(), customer.Id, dateTimeProvider.UtcNow);
            }, stageToken);

        return await CustomerWriteErrors.MapAsync(
            ct => transactions.ExecuteAsync(unitOfWork, StageAsync, TransactionIsolation.ReadCommitted,
                retryOnDeadlock: true, cancellationToken: ct),
            CustomerErrors.ConcurrencyConflict,
            cancellationToken: cancellationToken);
    }
}
