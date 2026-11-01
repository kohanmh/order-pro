using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.Infrastructure.FieldSales;

internal sealed class SalesLineRepository(FieldSalesDbContext context) : ISalesLineRepository
{
    public async Task<SalesLine?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.SalesLines.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.SalesLines.AnyAsync(x => x.Id == id, cancellationToken);

    public Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default) =>
        context.SalesLines.AnyAsync(
            x => x.Code == code && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public async Task<IReadOnlyList<SalesLineProduct>> GetProductsAsync(
        Guid salesLineId,
        CancellationToken cancellationToken = default) =>
        await context.SalesLineProducts.Where(x => x.SalesLineId == salesLineId).ToListAsync(cancellationToken);

    public void Insert(SalesLine salesLine) => context.SalesLines.Add(salesLine);

    public void InsertProduct(SalesLineProduct product) => context.SalesLineProducts.Add(product);

    public void RemoveProducts(IEnumerable<SalesLineProduct> products) =>
        context.SalesLineProducts.RemoveRange(products);

    public void SetOriginalRowVersion(SalesLine salesLine, byte[] rowVersion) =>
        context.Entry(salesLine).Property(x => x.RowVersion).OriginalValue = rowVersion;
}

internal sealed class VisitVerificationPolicyRepository(FieldSalesDbContext context)
    : IVisitVerificationPolicyRepository
{
    public async Task<VisitVerificationPolicy?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.VisitVerificationPolicies.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<VisitVerificationPolicy?> GetDefaultAsync(CancellationToken cancellationToken = default) =>
        await context.VisitVerificationPolicies.FirstOrDefaultAsync(x => x.IsDefault, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.VisitVerificationPolicies.AnyAsync(x => x.Id == id, cancellationToken);

    public Task<bool> HasDefaultAsync(Guid? excludeId, CancellationToken cancellationToken = default) =>
        context.VisitVerificationPolicies.AnyAsync(
            x => x.IsDefault && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public Task<bool> IsNameTakenAsync(string name, Guid? excludeId, CancellationToken cancellationToken = default) =>
        context.VisitVerificationPolicies.AnyAsync(
            x => x.Name == name && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void Insert(VisitVerificationPolicy policy) => context.VisitVerificationPolicies.Add(policy);

    public void SetOriginalRowVersion(VisitVerificationPolicy policy, byte[] rowVersion) =>
        context.Entry(policy).Property(x => x.RowVersion).OriginalValue = rowVersion;
}

internal sealed class VisitorProfileRepository(FieldSalesDbContext context) : IVisitorProfileRepository
{
    public async Task<VisitorProfile?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.VisitorProfiles.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<VisitorProfile?> GetBySubjectAsync(Guid subjectId, CancellationToken cancellationToken = default) =>
        await context.VisitorProfiles.FirstOrDefaultAsync(
            x => x.UserId == subjectId || x.Id == subjectId,
            cancellationToken);

    public async Task<VisitorProfile?> GetActiveBySubjectAsync(
        Guid subjectId,
        CancellationToken cancellationToken = default) =>
        await context.VisitorProfiles.FirstOrDefaultAsync(
            x => x.IsActive && (x.UserId == subjectId || x.Id == subjectId),
            cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.VisitorProfiles.AnyAsync(x => x.Id == id, cancellationToken);

    public Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default) =>
        context.VisitorProfiles.AnyAsync(
            x => x.Code == code && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public Task<bool> IsUserTakenAsync(Guid userId, Guid? excludeId, CancellationToken cancellationToken = default) =>
        context.VisitorProfiles.AnyAsync(
            x => x.UserId == userId && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void Insert(VisitorProfile profile) => context.VisitorProfiles.Add(profile);

    public void SetOriginalRowVersion(VisitorProfile profile, byte[] rowVersion) =>
        context.Entry(profile).Property(x => x.RowVersion).OriginalValue = rowVersion;
}

internal sealed class VisitorLocationRepository(FieldSalesDbContext context) : IVisitorLocationRepository
{
    public void Insert(VisitorLocation location) => context.VisitorLocations.Add(location);
}

internal sealed class RouteStoreRepository(FieldSalesDbContext context) : IRouteStoreRepository
{
    public async Task<RouteStore?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.RouteStores.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<RouteStore?> GetActiveStopAsync(
        Guid routeId,
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        await context.RouteStores.FirstOrDefaultAsync(
            x => x.RouteId == routeId && x.StoreId == storeId && x.IsActive && x.StoreIsActive,
            cancellationToken);

    public async Task<RouteStore?> GetStopAsync(
        Guid routeId,
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        await context.RouteStores.FirstOrDefaultAsync(
            x => x.RouteId == routeId && x.StoreId == storeId,
            cancellationToken);

    public void Insert(RouteStore store) => context.RouteStores.Add(store);

    public void Delete(RouteStore store) => context.RouteStores.Remove(store);
}

internal sealed class RouteScheduleRepository(FieldSalesDbContext context) : IRouteScheduleRepository
{
    public async Task<RouteSchedule?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.RouteSchedules.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<RouteSchedule>> ListActiveForRouteAsync(
        Guid routeId,
        CancellationToken cancellationToken = default) =>
        await context.RouteSchedules
            .Where(x => x.RouteId == routeId && x.IsActive)
            .ToListAsync(cancellationToken);

    public void Insert(RouteSchedule schedule) => context.RouteSchedules.Add(schedule);

    public void Delete(RouteSchedule schedule) => context.RouteSchedules.Remove(schedule);

    public void SetOriginalRowVersion(RouteSchedule schedule, byte[] rowVersion) =>
        context.Entry(schedule).Property(x => x.RowVersion).OriginalValue = rowVersion;
}

internal sealed class ScheduleExceptionRepository(FieldSalesDbContext context) : IScheduleExceptionRepository
{
    public async Task<ScheduleException?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.ScheduleExceptions.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ScheduleException>> ListForDayAsync(
        DateOnly day,
        CancellationToken cancellationToken = default) =>
        await context.ScheduleExceptions.Where(x => x.Date == day).ToListAsync(cancellationToken);

    public void Insert(ScheduleException exception) => context.ScheduleExceptions.Add(exception);

    public void Delete(ScheduleException exception) => context.ScheduleExceptions.Remove(exception);
}

internal sealed class RouteVisitRepository(FieldSalesDbContext context) : IRouteVisitRepository
{
    public async Task<RouteVisit?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.RouteVisits.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<RouteVisit?> GetOwnedAsync(
        Guid visitorId,
        Guid visitId,
        CancellationToken cancellationToken = default) =>
        await context.RouteVisits.FirstOrDefaultAsync(
            x => x.VisitorId == visitorId && x.Id == visitId,
            cancellationToken);

    public async Task<RouteVisit?> GetByClientOperationAsync(
        string clientOperationId,
        CancellationToken cancellationToken = default) =>
        await context.RouteVisits.FirstOrDefaultAsync(
            x => x.ClientOperationId == clientOperationId,
            cancellationToken);

    public void Insert(RouteVisit visit) => context.RouteVisits.Add(visit);

    public void Delete(RouteVisit visit) => context.RouteVisits.Remove(visit);
}

internal sealed class VisitActivityRepository(FieldSalesDbContext context) : IVisitActivityRepository
{
    public void Insert(VisitActivity activity) => context.VisitActivities.Add(activity);
}

internal sealed class AssistedOrderRepository(FieldSalesDbContext context) : IAssistedOrderRepository
{
    public async Task<AssistedOrder?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.AssistedOrders.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<AssistedOrder?> GetByClientOperationAsync(
        string clientOperationId,
        CancellationToken cancellationToken = default) =>
        await context.AssistedOrders.FirstOrDefaultAsync(
            x => x.ClientOperationId == clientOperationId,
            cancellationToken);

    public void Insert(AssistedOrder order) => context.AssistedOrders.Add(order);
}
