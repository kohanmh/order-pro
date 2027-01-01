using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;
using OrderPro.Modules.Assistant.Infrastructure.Database;

namespace OrderPro.Modules.Assistant.Infrastructure.Memories.Commands;

internal sealed class CustomerMemoryCommandRepository(CommandRepositoryContext<AssistantDbContext> context)
    : GenericCommandRepository<CustomerMemory, Guid, AssistantDbContext>(context), ICustomerMemoryCommandRepository
{
    public async Task<IReadOnlyList<CustomerMemory>> ListActiveMemoriesAsync(Guid customerId, Guid storeId, DateTime now, int limit, CancellationToken cancellationToken) =>
        await LoadDescendingWhereAsync(item => item.CustomerId == customerId && item.StoreId == storeId && item.Status == MemoryStatus.Confirmed && (item.ExpiresAtUtc == null || item.ExpiresAtUtc > now), item => item.UpdatedAtUtc, Math.Clamp(limit, 1, 50), cancellationToken);

    public async Task<IReadOnlyList<CustomerMemory>> ListCustomerMemoriesAsync(Guid customerId, Guid storeId, DateTime now, CancellationToken cancellationToken) =>
        await LoadOrderedWhereThenDescendingAsync(item => item.CustomerId == customerId && item.StoreId == storeId && item.Status != MemoryStatus.Rejected && (item.ExpiresAtUtc == null || item.ExpiresAtUtc > now), item => item.Status, item => item.UpdatedAtUtc, cancellationToken);

    public async Task<int> PurgeRejectedMemoriesAsync(DateTime olderThanUtc, CancellationToken cancellationToken)
    {
        List<CustomerMemory> rows = await LoadTopWhereAsync(item => item.Status == MemoryStatus.Rejected && item.UpdatedAtUtc < olderThanUtc, 200, cancellationToken);
        RemoveRelatedRange(rows);
        return rows.Count;
    }
}
