using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.Infrastructure.FieldSales;

internal sealed class VisitVerificationPolicyCommandRepository(CommandRepositoryContext<FieldSalesDbContext> context) : GenericCommandRepository<VisitVerificationPolicy, Guid, FieldSalesDbContext>(context), IVisitVerificationPolicyCommandRepository
{
    public override async Task<VisitVerificationPolicy?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<VisitVerificationPolicy>(x => x.Id == id, cancellationToken);

    public async Task<VisitVerificationPolicy?> GetDefaultAsync(CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<VisitVerificationPolicy>(x => x.IsDefault, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id, cancellationToken);

    public Task<bool> HasDefaultAsync(Guid? excludeId, CancellationToken cancellationToken = default) =>
        ExistsAsync(
            x => x.IsDefault && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public Task<bool> IsNameTakenAsync(string name, Guid? excludeId, CancellationToken cancellationToken = default) =>
        ExistsAsync(
            x => x.Name == name && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void SetOriginalRowVersion(VisitVerificationPolicy policy, byte[] rowVersion) =>
        SetOriginalValue(policy, x => x.RowVersion, rowVersion);
}
