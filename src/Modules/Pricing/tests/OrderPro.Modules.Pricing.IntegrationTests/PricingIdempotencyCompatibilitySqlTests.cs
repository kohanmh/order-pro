using System.Globalization;
using Dapper;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.Application.VendorPrices.Commands.CreateVendorPrice;
using OrderPro.Modules.Pricing.Application.VendorPrices.Commands.SetVendorPriceActivation;
using OrderPro.Modules.Pricing.Application.VendorPrices.Commands.UpdateVendorPrice;
using OrderPro.Modules.Pricing.Bootstrapper;
using OrderPro.Modules.Pricing.Domain;
using OrderPro.Modules.Pricing.Infrastructure.Database;
using OrderPro.Modules.Pricing.Testing;

namespace OrderPro.Modules.Pricing.IntegrationTests;

public sealed partial class PricingProviderSqlTests
{
    [Fact]
    public async Task Historical_pricing_receipts_replay_through_mediatr_without_rewriting_data()
    {
        await using DatabaseFixture fixture = await DatabaseFixture.CreateAsync();
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using (var setup = new PricingDbContext(fixture.PricingOptions))
        {
            await setup.Database.MigrateAsync(ct);
        }
        await fixture.CreatePrincipalsAsync(ct, includeCatalog: false);

        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:ReadDatabase"] = fixture.Read,
            ["ConnectionStrings:WriteDatabase"] = fixture.Write
        };
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication([PricingModule.ApplicationAssembly]);
        services.AddPricingModule(configuration);
        services.AddSingleton<IDateTimeProvider, Clock>();
        services.AddSingleton(Stub<ICatalogProductDirectoryApi>((method, _) => throw new NotSupportedException(method.Name)));
        services.AddSingleton(Stub<ICustomerStoreAccessApi>((method, _) => throw new NotSupportedException(method.Name)));
        services.AddSingleton(Stub<IStorageProvider>((method, _) => throw new NotSupportedException(method.Name)));
        await using ServiceProvider provider = services.BuildServiceProvider();
        await using var sql = new SqlConnection(fixture.Read);
        await using var seed = new SqlConnection(fixture.Connection);
        await sql.OpenAsync(ct);
        await seed.OpenAsync(ct);

        IEnumerable<(string Name, short Bytes)> columns = await sql.QueryAsync<(string Name, short Bytes)>(new CommandDefinition("""
            SELECT name, max_length FROM sys.columns WHERE object_id=OBJECT_ID(N'pricing.IdempotencyRecords');
            """, cancellationToken: ct));
        var lengths = columns.ToDictionary(column => column.Name, column => column.Bytes, StringComparer.Ordinal);
        Assert.Equal(200, lengths["OperationName"]);
        Assert.Equal(320, lengths["ScopeKey"]);
        Assert.Equal(320, lengths["IdempotencyKey"]);
        Assert.Equal(64, lengths["Fingerprint"]);
        Assert.Equal(4000, lengths["Result"]);

        const string stateSql = """
            SELECT (SELECT * FROM pricing.Vendors ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES),
                (SELECT * FROM pricing.VendorBranches ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES),
                (SELECT * FROM pricing.VendorProducts ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES),
                (SELECT * FROM pricing.VendorPrices ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES),
                (SELECT * FROM pricing.VendorPriceHistories ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES),
                (SELECT * FROM pricing.OutboxMessages ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES);
            """;
        (string Vendors, string Branches, string Products, string Prices, string History, string Outbox) before = await ReadBusinessState();
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        DateTime created = DateTime.UnixEpoch;
        DateTime completed = created.AddSeconds(11);
        DateTime expires = new(2099, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        Guid resourceId = PricingReceiptVectors.ResourceId;
        const string payload = "{\"historical\":true}";
        try
        {
            foreach ((string variant, CultureInfo culture) in new[]
                {
                    ("current", CultureInfo.InvariantCulture),
                    ("legacy-invariant", CultureInfo.InvariantCulture),
                    ("legacy-persian", CultureInfo.GetCultureInfo("fa-IR"))
                })
            {
                CultureInfo.CurrentCulture = culture;
                for (int index = 0; index < PricingReceiptVectors.Fingerprints.Count; index++)
                {
                    string key = $"{variant}-{index}";
                    // SQL collation handles the canonical key alias. The handler still trims the raw key.
                    string alias = $" {key.ToUpperInvariant()} ";
                    object command = PricingReceiptVectors.Commands(alias)[index];
                    (string current, string invariant, string persian) = PricingReceiptVectors.Fingerprints[command.GetType().Name];
                    string fingerprint = variant switch
                    {
                        "current" => current,
                        "legacy-invariant" => invariant,
                        _ => persian
                    };
                    var receiptId = Guid.NewGuid();
                    Assert.Equal(1, await seed.ExecuteAsync(new CommandDefinition("""
                        INSERT INTO pricing.IdempotencyRecords
                            (Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint, ResourceId, Result, ResultVersion,
                             CreatedAtUtc, CompletedAtUtc, ExpiresAtUtc)
                        VALUES (@receiptId, N'pricing-mutation', N'global', @key, @fingerprint, @resourceId, @payload, 1,
                                @created, @completed, @expires);
                        """, new { receiptId, key, fingerprint, resourceId, payload, created, completed, expires }, cancellationToken: ct)));

                    AssertReplay(command, await Send(command));
                    AssertReplay(command, await Send(command));
                    Result conflict = await Send(PricingReceiptVectors.Commands(alias, changed: true)[index]);
                    Assert.True(conflict.IsFailure);
                    Assert.Equal(PricingErrors.IdempotencyConflict, conflict.Error);

                    if (command is CreateVendorPriceCommand or UpdateVendorPriceCommand or SetVendorPriceActivationCommand)
                    {
                        object otherActor = PricingReceiptVectors.Commands(alias, actor: PricingReceiptVectors.Target)[index];
                        Result otherActorResult = await Send(otherActor);
                        if (command is CreateVendorPriceCommand)
                        {
                            Assert.True(otherActorResult.IsFailure);
                            Assert.Equal(PricingErrors.IdempotencyConflict, otherActorResult.Error);
                        }
                        else
                        {
                            AssertReplay(command, otherActorResult);
                        }
                    }

                    Assert.Equal(1, await sql.QuerySingleAsync<int>(new CommandDefinition("""
                        SELECT COUNT(*) FROM pricing.IdempotencyRecords
                        WHERE Id=@receiptId AND OperationName=N'pricing-mutation' AND ScopeKey=N'global'
                          AND CONVERT(varbinary(max), IdempotencyKey)=CONVERT(varbinary(max), @key)
                          AND CONVERT(varbinary(max), CONVERT(nvarchar(64), Fingerprint))=CONVERT(varbinary(max), @fingerprint)
                          AND ResourceId=@resourceId AND CONVERT(varbinary(max), Result)=CONVERT(varbinary(max), @payload)
                          AND ResultVersion=1
                          AND CreatedAtUtc=@created AND CompletedAtUtc=@completed AND ExpiresAtUtc=@expires;
                        """, new { receiptId, key, fingerprint, resourceId, payload, created, completed, expires }, cancellationToken: ct)));
                }
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }

        Assert.Equal(36, await sql.QuerySingleAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM pricing.IdempotencyRecords;", cancellationToken: ct)));
        Assert.Equal(before, await ReadBusinessState());

        async Task<(string Vendors, string Branches, string Products, string Prices, string History, string Outbox)> ReadBusinessState() =>
            await sql.QuerySingleAsync<(string, string, string, string, string, string)>(new CommandDefinition(stateSql, cancellationToken: ct));

        async Task<Result> Send(object command)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            return Assert.IsAssignableFrom<Result>(await scope.ServiceProvider.GetRequiredService<ISender>().Send(command, ct));
        }

        static void AssertReplay(object command, Result result)
        {
            Assert.True(result.IsSuccess, $"{command.GetType().Name}: {result.Error.Code}");
            if (result is Result<Guid> resource)
            {
                Assert.Equal(PricingReceiptVectors.ResourceId, resource.Value);
            }
        }
    }

    private sealed class PricingWriteInterruption : SaveChangesInterceptor
    {
        public bool FailAfterWrite { get; set; }
        public CancellationTokenSource? CancelAfterWrite { get; set; }
        public int InterruptedWrites { get; private set; }

        public override async ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (result == 0 || (CancelAfterWrite is null && !FailAfterWrite)
                || !eventData.Context!.ChangeTracker.Entries<IdempotencyRecord>().Any(row => row.Entity.IdempotencyKey == "offer-create"))
            {
                return result;
            }

            InterruptedWrites++;
            if (CancelAfterWrite is { } cancellation)
            {
                await cancellation.CancelAsync();
                cancellationToken.ThrowIfCancellationRequested();
            }

            throw new DbUpdateException("Injected failure after writing the offer, receipt and event.");
        }
    }
}
