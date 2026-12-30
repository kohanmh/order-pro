namespace OrderPro.Modules.Inventory.Domain.CycleCounts;

public interface ICycleCountCommandRepository : IGenericCommandRepository<CycleCount, Guid>
{
    Task<CycleCount?> GetWithLinesAsync(Guid id, CancellationToken cancellationToken = default);
    void SetOriginalRowVersion(CycleCount cycleCount, byte[] rowVersion);
}
