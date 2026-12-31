using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.Infrastructure.FieldSales;

internal sealed class ScheduleExceptionCommandRepository(CommandRepositoryContext<FieldSalesDbContext> context) : GenericCommandRepository<ScheduleException, Guid, FieldSalesDbContext>(context), IScheduleExceptionCommandRepository
{
    public override async Task<ScheduleException?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<ScheduleException>(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ScheduleException>> ListForDayAsync(
        DateOnly day,
        CancellationToken cancellationToken = default) =>
        await LoadAsync(x => x.Date == day, cancellationToken);

}
