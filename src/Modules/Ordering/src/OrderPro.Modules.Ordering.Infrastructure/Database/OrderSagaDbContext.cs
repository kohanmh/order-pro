using System.Text.Json;
using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Ordering.Presentation.Sagas.PlaceOrder;

namespace OrderPro.Modules.Ordering.Infrastructure.Database;

public class OrderSagaDbContext : SagaDbContext
{
    private static readonly JsonSerializerOptions LinesJsonOptions = new();

    internal static readonly ValueComparer<List<PlaceOrderSagaLine>> LinesComparer = new(
        (left, right) => SerializeLines(left) == SerializeLines(right),
        lines => SerializeLines(lines).GetHashCode(),
        lines => DeserializeLines(SerializeLines(lines)));

    public OrderSagaDbContext(DbContextOptions<OrderSagaDbContext> options)
        : base(options)
    {
    }

    protected override IEnumerable<ISagaClassMap> Configurations
    {
        get { yield return new PlaceOrderSagaStateMap(); }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Ordering);
        base.OnModelCreating(modelBuilder);
    }

    internal static string SerializeLines(List<PlaceOrderSagaLine>? lines) =>
        JsonSerializer.Serialize(lines ?? [], LinesJsonOptions);

    internal static List<PlaceOrderSagaLine> DeserializeLines(string? json) =>
        string.IsNullOrWhiteSpace(json)
            ? []
            : JsonSerializer.Deserialize<List<PlaceOrderSagaLine>>(json, LinesJsonOptions) ?? [];
}

public sealed class PlaceOrderSagaStateMap : SagaClassMap<PlaceOrderSagaState>
{
    protected override void Configure(EntityTypeBuilder<PlaceOrderSagaState> entity, ModelBuilder model)
    {
        entity.ToTable("PlaceOrderSagaState");

        entity.Property(x => x.CurrentState).HasMaxLength(64).IsRequired();
        entity.Property(x => x.Version).IsRequired();

        entity.Property(x => x.OrderId).IsRequired();
        entity.Property(x => x.CustomerId).IsRequired();
        entity.Property(x => x.UserId).IsRequired();
        entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        entity.Property(x => x.TotalMinorUnits).IsRequired();

        entity.Property(x => x.CustomerNameSnapshot).HasMaxLength(256).IsRequired();
        entity.Property(x => x.StoreNameSnapshot).HasMaxLength(256).IsRequired();
        entity.Property(x => x.VendorNameSnapshot).HasMaxLength(256).IsRequired();
        entity.Property(x => x.CustomerNationalCodeSnapshot).HasMaxLength(32).IsRequired();
        entity.Property(x => x.CustomerEconomicCodeSnapshot).HasMaxLength(32).IsRequired();
        entity.Property(x => x.CustomerAddressSnapshot).HasMaxLength(1024).IsRequired();
        entity.Property(x => x.CustomerPostalCodeSnapshot).HasMaxLength(32).IsRequired();
        entity.Property(x => x.StoreAddressSnapshot).HasMaxLength(1024).IsRequired();

        entity.Property(x => x.InventoryReserved).IsRequired();
        entity.Property(x => x.InvoiceIssued).IsRequired();

        entity.Property(x => x.Lines)
            .HasConversion(
                lines => OrderSagaDbContext.SerializeLines(lines),
                json => OrderSagaDbContext.DeserializeLines(json),
                OrderSagaDbContext.LinesComparer)
            .HasColumnType("nvarchar(max)")
            .HasColumnName("LinesJson")
            .IsRequired();
    }
}
