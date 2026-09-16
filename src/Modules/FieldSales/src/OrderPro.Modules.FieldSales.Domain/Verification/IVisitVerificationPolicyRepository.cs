namespace OrderPro.Modules.FieldSales.Domain.Verification;

public interface IVisitVerificationPolicyRepository
{
    Task<VisitVerificationPolicy?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<VisitVerificationPolicy?> GetDefaultAsync(CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> HasDefaultAsync(Guid? excludeId, CancellationToken cancellationToken = default);

    Task<bool> IsNameTakenAsync(string name, Guid? excludeId, CancellationToken cancellationToken = default);

    void Insert(VisitVerificationPolicy policy);

    void SetOriginalRowVersion(VisitVerificationPolicy policy, byte[] rowVersion);
}
