using OrderPro.BuildingBlocks.Application.Data;

using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Memories.Queries;

public interface ICustomerMemoryQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<CustomerMemory>> ListCustomerMemoriesAsync(
        Guid customerId,
        Guid storeId,
        DateTime now,
        CancellationToken cancellationToken);
    Task<(IReadOnlyList<CustomerMemory> Items, int Total)> SearchMemoriesAsync(
        int page,
        int pageSize,
        Guid? customerId,
        Guid? storeId,
        MemoryStatus? status,
        string? searchTerm,
        IReadOnlyCollection<Guid> matchedCustomerIds,
        IReadOnlyCollection<Guid> matchedStoreIds,
        IReadOnlyCollection<Guid> matchedUserIds,
        CancellationToken cancellationToken);
}
