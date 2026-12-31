using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.Infrastructure.FieldSales;

internal sealed class VisitorProfileCommandRepository(CommandRepositoryContext<FieldSalesDbContext> context) : GenericCommandRepository<VisitorProfile, Guid, FieldSalesDbContext>(context), IVisitorProfileCommandRepository
{
    public override async Task<VisitorProfile?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<VisitorProfile>(x => x.Id == id, cancellationToken);

    public async Task<VisitorProfile?> GetBySubjectAsync(Guid subjectId, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<VisitorProfile>(
            x => x.UserId == subjectId || x.Id == subjectId,
            cancellationToken);

    public async Task<VisitorProfile?> GetActiveBySubjectAsync(
        Guid subjectId,
        CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<VisitorProfile>(
            x => x.IsActive && (x.UserId == subjectId || x.Id == subjectId),
            cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id, cancellationToken);

    public Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default) =>
        ExistsAsync(
            x => x.Code == code && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public Task<bool> IsUserTakenAsync(Guid userId, Guid? excludeId, CancellationToken cancellationToken = default) =>
        ExistsAsync(
            x => x.UserId == userId && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void SetOriginalRowVersion(VisitorProfile profile, byte[] rowVersion) =>
        SetOriginalValue(profile, x => x.RowVersion, rowVersion);
}
