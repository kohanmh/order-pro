using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Commands;

internal sealed class CustomerMutationReceiptCommandRepository(CustomersDbContext context,
    ModuleIdempotencyStore<CustomersDbContext> idempotency, CustomersMessagingMode mode)
    : GenericCommandRepository<CustomerMutationReceipt, Guid, CustomersDbContext>(context), ICustomerMutationReceiptCommandRepository
{
    private const string MutationOperation = "customers-mutation";
    private const string MutationScope = "module";

    async Task<CustomerMutationReceipt?> ICustomerMutationReceiptCommandRepository.GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        if (mode.Unified && await idempotency.FindAsync(id, MutationOperation, MutationScope, cancellationToken) is { CompletedAtUtc: not null, ResourceId: not null } shared)
        {
            return Map(shared);
        }

        return CanReadLegacy ? await GetByIdAsync(id, cancellationToken) : null;
    }

    public async Task<CustomerMutationReceipt?> GetByKeyAsync(string key, CancellationToken cancellationToken = default)
    {
        if (mode.Unified && await idempotency.FindAsync(Identity(key), cancellationToken) is { CompletedAtUtc: not null, ResourceId: not null } shared)
        {
            return Map(shared);
        }

        return CanReadLegacy ? await Entities.AsNoTracking().SingleOrDefaultAsync(x => x.Key == key, cancellationToken) : null;
    }

    public void Insert(CustomerMutationReceipt receipt)
    {
        if (mode.Unified)
        {
            idempotency.StageCompleted(receipt.Id, Identity(receipt.Key), receipt.Fingerprint, receipt.ResourceId, receipt.CreatedAt);
        }
        else
        {
            Add(receipt);
        }
    }

    private static IdempotencyIdentity Identity(string key) => new(MutationOperation, MutationScope, key);
    private bool CanReadLegacy => !mode.Unified || mode.ReadLegacyReceipts;

    private static CustomerMutationReceipt Map(IdempotencyRecord record) =>
        CustomerMutationReceipt.CreateForEvent(record.Id, record.IdempotencyKey, record.Fingerprint,
            record.ResourceId!.Value, record.CreatedAtUtc);
}
