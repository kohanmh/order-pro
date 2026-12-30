using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.ArchitectureTests.Layers;

public sealed class IdempotencyConstraintModelTests
{
    [Fact]
    public void Sql_server_model_matches_shared_limits_and_independent_physical_contract()
    {
        DbContextOptions<CustomersDbContext> options = new DbContextOptionsBuilder<CustomersDbContext>()
            .UseSqlServer("Server=unused;Database=metadata_only;Integrated Security=true").Options;
        using var db = new CustomersDbContext(options);
        IEntityType receipt = db.Model.FindEntityType(typeof(IdempotencyRecord))!;
        Assert.Equal("customers", receipt.GetSchema());
        Assert.Equal("IdempotencyRecords", receipt.GetTableName());
        Assert.Equal("Id", Assert.Single(receipt.FindPrimaryKey()!.Properties).Name);

        AssertColumn(receipt, nameof(IdempotencyRecord.OperationName), IdempotencyIdentity.MaxOperationLength, 100, "nvarchar(100)", true, false);
        AssertColumn(receipt, nameof(IdempotencyRecord.ScopeKey), IdempotencyIdentity.MaxScopeLength, 160, "nvarchar(160)", true, false);
        AssertColumn(receipt, nameof(IdempotencyRecord.IdempotencyKey), IdempotencyKey.MaxLength, 160, "nvarchar(160)", true, false);
        AssertColumn(receipt, nameof(IdempotencyRecord.Fingerprint), IdempotencyFingerprintCapacity.MaxLength, 64, "varchar(64)", false, false);
        AssertColumn(receipt, nameof(IdempotencyRecord.Result), IdempotencyCompletion.MaxPayloadLength, 2000, "nvarchar(2000)", true, true);
        IProperty version = receipt.FindProperty(nameof(IdempotencyRecord.ResultVersion))!;
        Assert.Equal("int", version.GetColumnType());
        Assert.False(version.IsNullable);
        IIndex uniqueness = Assert.Single(receipt.GetIndexes(), index => index.IsUnique);
        Assert.Equal("OperationName,ScopeKey,IdempotencyKey", string.Join(',', uniqueness.Properties.Select(x => x.Name)));
        Assert.Null(uniqueness.GetFilter());
        Assert.Equal("[ExpiresAtUtc] IS NOT NULL", Assert.Single(receipt.GetIndexes(), index => !index.IsUnique).GetFilter());

        IEntityType ledger = db.Model.FindEntityType(typeof(CustomerCreditLedger))!;
        Assert.Equal("customers", ledger.GetSchema());
        Assert.Equal("CustomerCreditLedgers", ledger.GetTableName());
        AssertColumn(ledger, nameof(CustomerCreditLedger.IdempotencyKey), IdempotencyKey.MaxLength, 160, "nvarchar(160)", true, false);
        IIndex ledgerKey = Assert.Single(ledger.GetIndexes(), index => index.IsUnique);
        Assert.Equal("IdempotencyKey", Assert.Single(ledgerKey.Properties).Name);
        Assert.Equal("[IdempotencyKey] <> N''", ledgerKey.GetFilter());

        IEntityType store = db.Model.FindEntityType(typeof(Store))!;
        AssertColumn(store, nameof(Store.RegistrationFingerprint), IdempotencyFingerprintCapacity.MaxLength, 64, "nvarchar(64)", true, true);

        // Model/snapshot comparison only: never opens the configured connection.
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal(System.Data.ConnectionState.Closed, db.Database.GetDbConnection().State);
    }

    private static void AssertColumn(IEntityType entity, string name, int sharedLimit, int physicalLimit, string sqlType, bool unicode, bool nullable)
    {
        IProperty property = entity.FindProperty(name)!;
        Assert.Equal(physicalLimit, sharedLimit);
        Assert.Equal(sharedLimit, property.GetMaxLength());
        Assert.Equal(sqlType, property.GetColumnType());
        Assert.Equal(unicode, property.GetRelationalTypeMapping().IsUnicode);
        Assert.Equal(nullable, property.IsNullable);
        Assert.Equal(name, property.GetColumnName(StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema())));
    }
}
