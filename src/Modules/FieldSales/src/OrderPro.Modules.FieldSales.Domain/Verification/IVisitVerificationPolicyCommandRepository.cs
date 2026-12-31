using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.Verification;

public interface IVisitVerificationPolicyCommandRepository : IGenericCommandRepository<VisitVerificationPolicy, Guid>
{
    Task<VisitVerificationPolicy?> GetDefaultAsync(CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> HasDefaultAsync(Guid? excludeId, CancellationToken cancellationToken = default);

    Task<bool> IsNameTakenAsync(string name, Guid? excludeId, CancellationToken cancellationToken = default);

    void SetOriginalRowVersion(VisitVerificationPolicy policy, byte[] rowVersion);
}
