using System.Diagnostics.Metrics;
using System.Globalization;
using System.Security.Cryptography;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.RegisterUnverifiedCustomer;

internal sealed class RegisterUnverifiedCustomerCommandHandler(
    ICustomerCommandRepository customers,
    IBusinessIdempotency<CustomersWriteModule> idempotency,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions,
    IDateTimeProvider clock) : ICommandHandler<RegisterUnverifiedCustomerCommand, Guid>
{
    private static readonly Meter MessagingMeter = new("OrderPro.Customers.Messaging");
    private static readonly Counter<long> RegistrationReplays =
        MessagingMeter.CreateCounter<long>("orderpro.customers.inbox.registration_replays");

    public async Task<Result<Guid>> Handle(RegisterUnverifiedCustomerCommand request, CancellationToken cancellationToken)
    {
        Result result = await transactions.ExecuteAsync(
            unitOfWork,
            async token => await StageAsync(request, token),
            TransactionIsolation.Serializable,
            retryOnDeadlock: true,
            cancellationToken: cancellationToken);

        return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
    }

    private Task<Result> StageAsync(RegisterUnverifiedCustomerCommand request, CancellationToken cancellationToken)
    {
        string key = $"user-registered:{request.EventId:D}";
        BusinessIdempotencyRequest operation = idempotency.Prepare(CustomersIdempotencyPolicy.Mutation(
            "customers.register-unverified-customer", key, [request.UserId, request.FirstName, request.LastName], eventId: request.EventId));
        return idempotency.ExecuteForResourceAsync(operation, async token =>
        {
            string code = RandomNumberGenerator.GetInt32(1, 999_999).ToString(CultureInfo.InvariantCulture);
            if (await customers.IsCodeTakenAsync(code, null, token))
            {
                return Result.Failure<Guid>(CustomerErrors.CodeAlreadyExists(code));
            }

            DateTime now = clock.UtcNow;
            Result<Customer> creation = Customer.Create(request.FirstName, code, request.FirstName, request.LastName,
                string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, 0,
                code, code, null, now);
            if (creation.IsFailure)
            {
                return Result.Failure<Guid>(creation.Error);
            }

            Customer customer = creation.Value;
            customer.SetActive(false, now);
            customer.GrantMembership(request.UserId);
            customers.Add(customer);
            return IdempotencyMutation.Completed(Result.Success(customer.Id), customer.Id, now);
        }, cancellationToken, onReplay: () => RegistrationReplays.Add(1));
    }
}
