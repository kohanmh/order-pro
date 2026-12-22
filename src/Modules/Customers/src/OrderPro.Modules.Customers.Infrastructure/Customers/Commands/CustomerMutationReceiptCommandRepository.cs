using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Commands;

internal sealed class CustomerMutationReceiptCommandRepository(CommandRepositoryContext<CustomersDbContext> context,
    ModuleIdempotencyStore<CustomersDbContext> idempotency)
    : GenericCommandRepository<CustomerMutationReceipt, Guid, CustomersDbContext>(context), ICustomerMutationReceiptCommandRepository
{
    private const string MutationOperation = "customers-mutation";
    private const string MutationScope = "module";

    async Task<CustomerMutationReceipt?> ICustomerMutationReceiptCommandRepository.GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await idempotency.FindAsync(id, MutationOperation, MutationScope, cancellationToken) is { CompletedAtUtc: not null, ResourceId: not null } shared)
        {
            return Map(shared);
        }

        return null;
    }

    public async Task<CustomerMutationReceipt?> GetByKeyAsync(string key, CancellationToken cancellationToken = default)
    {
        if (await idempotency.FindAsync(Identity(key), cancellationToken) is { CompletedAtUtc: not null, ResourceId: not null } shared)
        {
            return Map(shared);
        }

        return null;
    }

    public void Insert(CustomerMutationReceipt receipt) =>
        idempotency.StageCompleted(receipt.Id, Identity(receipt.Key), receipt.Fingerprint, receipt.ResourceId, receipt.CreatedAt);

    private static IdempotencyIdentity Identity(string key) => new(MutationOperation, MutationScope, key);

    private static CustomerMutationReceipt Map(IdempotencyRecord record) =>
        CustomerMutationReceipt.CreateForEvent(record.Id, record.IdempotencyKey, record.Fingerprint,
            record.ResourceId!.Value, record.CreatedAtUtc);
}
