namespace OrderPro.Modules.Inventory.Domain.Documents;

public interface ICycleCountRepository
{
    Task<CycleCount?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<CycleCount?> GetWithLinesAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(CycleCount cycleCount);
    void InsertLine(CycleCountLine line);
    void SetOriginalRowVersion(CycleCount cycleCount, byte[] rowVersion);
}
