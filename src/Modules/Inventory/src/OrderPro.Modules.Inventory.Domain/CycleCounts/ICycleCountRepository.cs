namespace OrderPro.Modules.Inventory.Domain.CycleCounts;

public interface ICycleCountRepository
{
    Task<CycleCount?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<CycleCount?> GetWithLinesAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(CycleCount cycleCount);
    void SetOriginalRowVersion(CycleCount cycleCount, byte[] rowVersion);
}
