namespace OrderPro.Modules.FieldSales.Domain.Visitors;

public interface IVisitorProfileRepository
{
    Task<VisitorProfile?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<VisitorProfile?> GetBySubjectAsync(Guid subjectId, CancellationToken cancellationToken = default);

    Task<VisitorProfile?> GetActiveBySubjectAsync(Guid subjectId, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default);

    Task<bool> IsUserTakenAsync(Guid userId, Guid? excludeId, CancellationToken cancellationToken = default);

    void Insert(VisitorProfile profile);

    void SetOriginalRowVersion(VisitorProfile profile, byte[] rowVersion);
}
