using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.DeliveryAssignments;
using OrderPro.Modules.Ordering.Domain.DeliveryAssignments.DeliveryStatusHistories;
using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.DeliverySlots;
using OrderPro.Modules.Ordering.Domain.DriverLiabilities;
using OrderPro.Modules.Ordering.Domain.OrderExceptions;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.Modules.Ordering.Domain.ProductSubstitutions;
using OrderPro.Modules.Ordering.Domain.ProofOfDeliveryDeletionJobs;
using OrderPro.Modules.Ordering.Domain.ReturnItems;
using OrderPro.Modules.Ordering.Domain.ReturnReceipts;
using OrderPro.Modules.Ordering.Domain.ReturnReceipts.ReturnReceiptLines;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentAllocations;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Proofs;
using OrderPro.Modules.Ordering.Application.Proofs.Commands.UploadProofOfDelivery;
using OrderPro.Modules.Ordering.Infrastructure.Database;
using OrderPro.Modules.Ordering.Infrastructure.Proofs;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class PersistenceModelTests
{
    [Fact]
    public void Order_external_fields_match_the_existing_sql_columns()
    {
        using OrderingDbContext context = CreateContext();
        IEntityType order = context.Model.FindEntityType(typeof(Order))!;
        var table = StoreObjectIdentifier.Table("Orders", "ordering");
        (string Name, string SqlType)[] columns =
        [
            (nameof(Order.P_SaleDocState), "nvarchar(50)"),
            (nameof(Order.P_SaleDocDesc), "nvarchar(500)"),
            (nameof(Order.P_whDisDate), "nvarchar(50)"),
            (nameof(Order.P_DistName), "nvarchar(500)"),
            (nameof(Order.P_whDisCode), "nvarchar(250)"),
            (nameof(Order.P_DriverName), "nvarchar(500)"),
            (nameof(Order.P_DistID), "decimal(18,3)"),
            (nameof(Order.P_DriverID), "decimal(18,3)"),
            (nameof(Order.P_SaledocID), "nvarchar(250)"),
            (nameof(Order.P_SaleDocCode), "nvarchar(250)"),
            (nameof(Order.DistributorOTP), "bigint"),
            (nameof(Order.DistributorOTPVerfiy), "datetime")
        ];

        foreach ((string name, string sqlType) in columns)
        {
            IProperty property = order.FindProperty(name)!;
            Assert.Equal(name, property.GetColumnName(table));
            Assert.Equal(sqlType, property.GetColumnType());
            Assert.True(property.IsNullable);
        }
    }

    [Fact]
    public async Task ProofStoreDeletesOnlyWithinConfiguredPrivateRoot()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        string root = Path.Combine(Path.GetTempPath(), "orderpro-proof-test-" + Guid.NewGuid().ToString("N"));
        string folder = Path.Combine(root, "proof_of_delivery", "photos");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, "proof.jpg");
        await File.WriteAllTextAsync(file, "private", cancellationToken);
        try
        {
            var store = new FileSystemProofObjectStore(new ProofStorageOptions(root));
            Result<Stream> opened = await store.OpenReadAsync("proof_of_delivery/photos/proof.jpg", cancellationToken);
            Assert.True(opened.IsSuccess);
            await using (opened.Value)
            {
                Assert.True(opened.Value.CanRead);
            }

            Result deleted = await store.DeleteAsync("proof_of_delivery/photos/proof.jpg", cancellationToken);
            Assert.True(deleted.IsSuccess);
            Assert.False(File.Exists(file));

            var handler = new UploadProofOfDeliveryCommandHandler(store);
            byte[] jpeg = [0xff, 0xd8, 0xff, 1];
            Result<ProofUploadResponse> uploaded = await handler.Handle(
                new UploadProofOfDeliveryCommand(jpeg, "image/jpeg", jpeg.LongLength),
                cancellationToken);
            Assert.True(uploaded.IsSuccess);
            Assert.StartsWith("proof_of_delivery/photos/", uploaded.Value.ObjectKey, StringComparison.Ordinal);
            Assert.True(File.Exists(Path.Combine(root, uploaded.Value.ObjectKey.Replace('/', Path.DirectorySeparatorChar))));

            Result<ProofUploadResponse> executable = await handler.Handle(
                new UploadProofOfDeliveryCommand([1], "application/octet-stream", 1),
                cancellationToken);
            Assert.True(executable.IsFailure);
            Assert.Equal(ProofErrors.ContentTypeInvalid, executable.Error);

            Result<ProofUploadResponse> spoofed = await handler.Handle(
                new UploadProofOfDeliveryCommand([1, 2, 3], "image/jpeg", 3),
                cancellationToken);
            Assert.True(spoofed.IsFailure);
            Assert.Equal(ProofErrors.ContentInvalid, spoofed.Error);

            Result<ProofUploadResponse> oversized = await handler.Handle(
                new UploadProofOfDeliveryCommand([1], "image/jpeg", 10 * 1024 * 1024 + 1),
                cancellationToken);
            Assert.True(oversized.IsFailure);

            Result traversal = await store.DeleteAsync("../../outside.txt", cancellationToken);
            Assert.True(traversal.IsFailure);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    [Fact]
    public void ModelContainsOwnedSchemaWithoutInboxOutbox()
    {
        using OrderingDbContext context = CreateContext();

        Assert.Equal("ordering", context.Model.GetDefaultSchema());
        Assert.Null(context.Model.FindEntityType("OrderPro.Modules.Ordering.Domain.Orders.OutboxRecord"));
        Assert.Null(context.Model.FindEntityType("OrderPro.Modules.Ordering.Domain.Orders.InboxRecord"));
        Assert.NotNull(context.Model.FindEntityType(typeof(DeliveryAssignment)));
        Assert.NotNull(context.Model.FindEntityType(typeof(DeliveryStatusHistory)));

        IEntityType slot = context.Model.FindEntityType(typeof(DeliverySlot))!;
        Assert.NotNull(slot);
        Assert.True(slot.FindProperty(nameof(DeliverySlot.RowVersion))!.IsConcurrencyToken);
        Assert.DoesNotContain(slot.GetIndexes(), x => x.IsUnique);

        Assert.NotNull(context.Model.FindEntityType(typeof(DeliveryRoute)));
        IEntityType deliveryRoute = context.Model.FindEntityType(typeof(DeliveryRoute))!;
        Assert.True(deliveryRoute.FindProperty(nameof(DeliveryRoute.RowVersion))!.IsConcurrencyToken);
        Assert.DoesNotContain(deliveryRoute.GetIndexes(), x => x.IsUnique);
        Assert.NotNull(context.Model.FindEntityType(typeof(RouteStop)));
        Assert.True(context.Model.FindEntityType(typeof(RouteStop))!
            .FindProperty(nameof(RouteStop.RowVersion))!.IsConcurrencyToken);
        Assert.Null(context.Model.FindEntityType(typeof(RoutingOperation)));
        Assert.Contains(context.Model.FindEntityType(typeof(OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified.IdempotencyRecord))!.GetIndexes(), x => x.IsUnique);
        Assert.NotNull(context.Model.FindEntityType(typeof(Shipment)));
        Assert.True(context.Model.FindEntityType(typeof(Shipment))!
            .FindProperty(nameof(Shipment.RowVersion))!.IsConcurrencyToken);
        Assert.DoesNotContain(context.Model.FindEntityType(typeof(ShipmentAllocation))!.GetIndexes(), x => x.IsUnique);
        Assert.NotNull(context.Model.FindEntityType(typeof(ProductSubstitution)));
        Assert.NotNull(context.Model.FindEntityType(typeof(OrderException)));
        Assert.DoesNotContain(context.Model.FindEntityType(typeof(ReturnItem))!.GetIndexes(), x => x.IsUnique);
        Assert.DoesNotContain(context.Model.FindEntityType(typeof(ReturnReceipt))!.GetIndexes(), x => x.IsUnique);
        Assert.DoesNotContain(context.Model.FindEntityType(typeof(ReturnReceiptLine))!.GetIndexes(), x => x.IsUnique);
        Assert.True(context.Model.FindEntityType(typeof(DriverLiability))!
            .FindProperty(nameof(DriverLiability.RowVersion))!.IsConcurrencyToken);

        IEntityType cart = context.Model.FindEntityType(typeof(Cart))!;
        Assert.True(cart.FindProperty(nameof(Cart.RowVersion))!.IsConcurrencyToken);

        IEntityType cartItem = context.Model.FindEntityType(typeof(CartItem))!;
        Assert.True(cartItem.FindProperty(nameof(CartItem.RowVersion))!.IsConcurrencyToken);
        Assert.NotNull(cartItem.FindProperty(nameof(CartItem.ProductMinimumQuantity)));
        Assert.NotNull(cartItem.FindProperty(nameof(CartItem.ProductMaximumQuantity)));
        Assert.NotNull(cartItem.FindProperty(nameof(CartItem.PackSize)));
        Assert.NotNull(cartItem.FindProperty(nameof(CartItem.OfferMinimumQuantity)));
        Assert.DoesNotContain(cartItem.GetIndexes(), x => x.IsUnique);

        Assert.True(context.Model.FindEntityType(typeof(ProofOfDeliveryDeletionJob))!
            .FindProperty(nameof(ProofOfDeliveryDeletionJob.RowVersion))!.IsConcurrencyToken);
        Assert.True(context.Model.FindEntityType(typeof(PaymentMethod))!
            .FindProperty(nameof(PaymentMethod.RowVersion))!.IsConcurrencyToken);
        Assert.True(context.Model.FindEntityType(typeof(DeliveryMethod))!
            .FindProperty(nameof(DeliveryMethod.RowVersion))!.IsConcurrencyToken);

        IEntityType vendorOrder = context.Model.FindEntityType(typeof(VendorOrder))!;
        Assert.True(vendorOrder.FindProperty(nameof(VendorOrder.RowVersion))!.IsConcurrencyToken);
        Assert.NotNull(vendorOrder.FindProperty(nameof(VendorOrder.DiscountMinorUnits)));
        Assert.NotNull(vendorOrder.FindProperty(nameof(VendorOrder.TaxMinorUnits)));
        Assert.NotNull(vendorOrder.FindProperty(nameof(VendorOrder.TotalMinorUnits)));
        Assert.DoesNotContain(vendorOrder.GetIndexes(), x => x.IsUnique);

        IEntityType order = context.Model.FindEntityType(typeof(Order))!;
        Assert.NotNull(order.FindProperty(nameof(Order.UserId)));
        Assert.NotNull(order.FindProperty(nameof(Order.SubtotalMinorUnits)));
        Assert.NotNull(order.FindProperty(nameof(Order.DiscountMinorUnits)));
        Assert.NotNull(order.FindProperty(nameof(Order.TaxMinorUnits)));
        Assert.DoesNotContain(order.GetIndexes(), x => x.IsUnique);

        IEntityType line = context.Model.FindEntityType(typeof(OrderLine))!;
        Assert.NotNull(line.FindProperty(nameof(OrderLine.PriceId)));
        Assert.NotNull(line.FindProperty(nameof(OrderLine.VendorProductId)));
        Assert.NotNull(line.FindProperty(nameof(OrderLine.DiscountMinorUnits)));
        Assert.NotNull(line.FindProperty(nameof(OrderLine.VendorBranchId)));
        Assert.NotNull(line.FindProperty(nameof(OrderLine.TaxPercent)));
        Assert.NotNull(line.FindProperty(nameof(OrderLine.TaxMinorUnits)));
        Assert.DoesNotContain(line.GetIndexes(), x => x.IsUnique);

        Assert.All(
            new[] { typeof(Order), typeof(Cart), typeof(VendorOrder), typeof(DeliverySlot) },
            type => Assert.Null(context.Model.FindEntityType(type)!.FindProperty("TenantId")));
    }

    internal static OrderingDbContext CreateContext()
    {
        DbContextOptions<OrderingDbContext> options = new DbContextOptionsBuilder<OrderingDbContext>()
            .UseSqlServer("Server=localhost;Database=ModelOnly;User Id=sa;Password=NotUsed_123!;TrustServerCertificate=True")
            .Options;
        return new OrderingDbContext(options);
    }
}
