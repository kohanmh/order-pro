using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.IntegrationTests;

public sealed class PersistenceModelTests
{
    [Fact]
    public void ModelContainsOwnedSchemaAndOnlySharedMessagingTables()
    {
        using FieldSalesDbContext context = CreateContext();

        Assert.Equal("fieldsales", context.Model.GetDefaultSchema());
        Assert.False(context.Database.HasPendingModelChanges());
        string[] tables = [.. context.Model.GetEntityTypes().Select(x => x.GetTableName()!).Distinct().Order()];
        Assert.Contains("InboxMessages", tables);
        Assert.Contains("OutboxMessages", tables);
        Assert.Contains("IdempotencyRecords", tables);
        Assert.Equal(15, tables.Length);
        Assert.Null(context.Model.FindEntityType("OrderPro.Modules.FieldSales.Domain.SalesRoutes.OutboxRecord"));
        Assert.Null(context.Model.FindEntityType("OrderPro.Modules.FieldSales.Domain.SalesRoutes.InboxRecord"));
        Assert.NotNull(context.Model.FindEntityType(typeof(SalesRoute)));

        IEntityType visit = context.Model.FindEntityType(typeof(RouteVisit))!;
        Assert.NotNull(visit);
        Assert.Null(visit.FindProperty("TenantId"));
        Assert.NotNull(context.Model.FindEntityType(typeof(AssistedOrder)));

        IEntityType visitor = context.Model.FindEntityType(typeof(VisitorProfile))!;
        Assert.True(visitor.FindProperty(nameof(VisitorProfile.RowVersion))!.IsConcurrencyToken);
        Assert.Null(visitor.FindProperty("TenantId"));

        Assert.NotNull(context.Model.FindEntityType(typeof(RouteStore)));

        IEntityType schedule = context.Model.FindEntityType(typeof(RouteSchedule))!;
        Assert.True(schedule.FindProperty(nameof(RouteSchedule.RowVersion))!.IsConcurrencyToken);

        Assert.NotNull(context.Model.FindEntityType(typeof(VisitVerificationPolicy)));
        Assert.True(context.Model.FindEntityType(typeof(SalesRoute))!
            .FindProperty(nameof(SalesRoute.RowVersion))!.IsConcurrencyToken);
        Assert.True(context.Model.FindEntityType(typeof(SalesLine))!
            .FindProperty(nameof(SalesLine.RowVersion))!.IsConcurrencyToken);
        Assert.All(
            new[] { typeof(SalesRoute), typeof(RouteVisit), typeof(VisitorProfile), typeof(SalesLine) },
            type => Assert.Null(context.Model.FindEntityType(type)!.FindProperty("TenantId")));
    }

    internal static FieldSalesDbContext CreateContext()
    {
        DbContextOptions<FieldSalesDbContext> options = new DbContextOptionsBuilder<FieldSalesDbContext>()
            .UseSqlServer("Server=localhost;Database=ModelOnly;User Id=sa;Password=NotUsed_123!;TrustServerCertificate=True")
            .Options;
        return new FieldSalesDbContext(options);
    }
}
