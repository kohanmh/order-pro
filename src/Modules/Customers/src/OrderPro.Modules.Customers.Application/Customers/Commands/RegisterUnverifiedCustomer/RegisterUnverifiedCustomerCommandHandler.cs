using System.Diagnostics.Metrics;
using System.Globalization;
using System.Security.Cryptography;
using OrderPro.Modules.Customers.Application.Customers.Commands.Idempotency;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.RegisterUnverifiedCustomer;

internal sealed class RegisterUnverifiedCustomerCommandHandler(
    ICustomerCommandRepository customers,
    ICustomerMutationReceiptCommandRepository receipts,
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

    private async Task<Result<Guid>> StageAsync(RegisterUnverifiedCustomerCommand request, CancellationToken cancellationToken)
    {
        string key = $"user-registered:{request.EventId:D}";
        string fingerprint = IdempotencyFingerprint.Compute(request.UserId, request.FirstName, request.LastName);
        CustomerMutationReceipt? receipt = await receipts.GetByIdAsync(request.EventId, cancellationToken);
        if (receipt is not null)
        {
            if (receipt.Key != key || receipt.Fingerprint != fingerprint)
            {
                return Result.Failure<Guid>(CustomerErrors.IdempotencyConflict);
            }

            RegistrationReplays.Add(1);
            return Result.Success(receipt.ResourceId);
        }

        string code = RandomNumberGenerator.GetInt32(1, 999_999).ToString(CultureInfo.InvariantCulture);
        if (await customers.IsCodeTakenAsync(code, null, cancellationToken))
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
        receipts.Insert(CustomerMutationReceipt.CreateForEvent(request.EventId, key, fingerprint, customer.Id, now));
        return customer.Id;
    }
}
