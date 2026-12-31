using System.Reflection;
using Dapper;
using MassTransit;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Bootstrapper;
using OrderPro.Modules.Catalog.Infrastructure.Database;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.FieldSales.PublicApi;
using OrderPro.Modules.Pricing.Application.Vendors.Commands.CreateVendor;
using OrderPro.Modules.Pricing.Application.Vendors.Commands.UpdateVendor;
using OrderPro.Modules.Pricing.Application.Vendors.Commands.ArchiveVendor;
using OrderPro.Modules.Pricing.Application.VendorBranches.Commands.CreateVendorBranch;
using OrderPro.Modules.Pricing.Application.VendorBranches.Commands.UpdateVendorBranch;
using OrderPro.Modules.Pricing.Application.VendorBranches.Commands.ArchiveVendorBranch;
using OrderPro.Modules.Pricing.Application.VendorProducts.Commands.CreateVendorProduct;
using OrderPro.Modules.Pricing.Application.VendorProducts.Commands.ImportVendorProducts;
using OrderPro.Modules.Pricing.Application.VendorPrices.Commands.ImportVendorPrices;
using OrderPro.Modules.Pricing.Application.VendorProducts.Commands.UpdateVendorProduct;
using OrderPro.Modules.Pricing.Application.VendorProducts.Commands.ArchiveVendorProduct;
using OrderPro.Modules.Pricing.Application.VendorPrices.Commands.CreateVendorPrice;
using OrderPro.Modules.Pricing.Application.VendorPrices.Commands.UpdateVendorPrice;
using OrderPro.Modules.Pricing.Application.VendorPrices.Commands.SetVendorPriceActivation;
using OrderPro.Modules.Pricing.Bootstrapper;
using OrderPro.Modules.Pricing.Domain;
using OrderPro.Modules.Pricing.Infrastructure.Database;
using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.Modules.Pricing.Application.Vendors.Queries;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetAdminVendorBranches;
using OrderPro.Modules.Pricing.Application.VendorProducts.Queries;
using OrderPro.Modules.Pricing.Application.VendorPrices.Queries;
using OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrices;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveProductOffers;

namespace OrderPro.Modules.Pricing.IntegrationTests;

public sealed partial class PricingProviderSqlTests
{
    [Fact]
    public async Task Legacy_cutover_preserves_history_and_rejects_pending_outbox_and_duplicate_keys()
    {
        await using DatabaseFixture fixture = await DatabaseFixture.CreateAsync();
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var context = new PricingDbContext(fixture.PricingOptions);
        IMigrator migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync("20261213072551_AddBranchCoverage", ct);
        await using var sql = new SqlConnection(fixture.Connection);
        Guid pending = Guid.NewGuid(), receipt = Guid.NewGuid(), duplicate = Guid.NewGuid(), resource = Guid.NewGuid();
        string fingerprint = new('a', 64);
        await sql.ExecuteAsync(new CommandDefinition("""
            INSERT INTO pricing.OutboxMessages(Id,Type,Content,OccurredOnUtc) VALUES(@pending,N'legacy',N'{}',SYSUTCDATETIME());
            INSERT INTO pricing.MutationReceipts(Id,[Key],Fingerprint,ResourceId,CreatedAtUtc)
            VALUES(@receipt,N'legacy',@fingerprint,@resource,SYSUTCDATETIME()),(@duplicate,N'legacy',@fingerprint,@resource,SYSUTCDATETIME());
            """, new { pending, receipt, duplicate, fingerprint, resource }, cancellationToken: ct));
        SqlException blocked = await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync(cancellationToken: ct));
        Assert.Equal(51211, blocked.Number);
        Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(*) FROM pricing.OutboxMessages WHERE Id=@pending AND ProcessedOnUtc IS NULL;", new { pending }, cancellationToken: ct)));
        await sql.ExecuteAsync(new CommandDefinition("UPDATE pricing.OutboxMessages SET ProcessedOnUtc=SYSUTCDATETIME() WHERE Id=@pending;", new { pending }, cancellationToken: ct));
        SqlException duplicateBlocked = await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync(cancellationToken: ct));
        Assert.Equal(51212, duplicateBlocked.Number);
        await sql.ExecuteAsync(new CommandDefinition("DELETE FROM pricing.MutationReceipts WHERE Id=@duplicate;", new { duplicate }, cancellationToken: ct));
        await migrator.MigrateAsync(cancellationToken: ct);
        Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(*) FROM pricing.IdempotencyRecords WHERE Id=@receipt AND OperationName=N'pricing-mutation' AND ScopeKey=N'global'
                AND IdempotencyKey=N'legacy' AND Fingerprint=@fingerprint AND ResourceId=@resource AND CompletedAtUtc IS NOT NULL;
            """, new { receipt, resource, fingerprint }, cancellationToken: ct)));
        Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(*) FROM pricing_messaging_archive.MutationReceipts WHERE Id=@receipt;", new { receipt }, cancellationToken: ct)));
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Actual_pricing_commands_and_shared_messaging_commit_to_sql_and_catalog_through_rabbitmq()
    {
        string? rabbit = Environment.GetEnvironmentVariable("ORDERPRO_PRICING_TEST_RABBITMQ");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(rabbit), "Use an isolated RabbitMQ broker.");
        await using DatabaseFixture fixture = await DatabaseFixture.CreateAsync();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(110));
        CancellationToken ct = timeout.Token;

        await using (var pricing = new PricingDbContext(fixture.PricingOptions))
        {
            await pricing.Database.MigrateAsync(ct);
            Assert.False(pricing.Database.HasPendingModelChanges());
        }
        await using (var catalog = new CatalogDbContext(fixture.CatalogOptions))
        {
            await catalog.Database.MigrateAsync(ct);
        }
        await fixture.CreatePrincipalsAsync(ct);
        var productId = Guid.NewGuid();
        Guid vendorId = Guid.Empty;
        var interruption = new PricingWriteInterruption();
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        builder.Configuration["ConnectionStrings:WriteDatabase"] = fixture.Write;
        builder.Configuration["ConnectionStrings:ReadDatabase"] = fixture.Read;
        builder.Configuration["Pricing:Messaging:Unified:Delivery:PollMilliseconds"] = "200";
        builder.Configuration["Catalog:Messaging:Unified:Delivery:PollMilliseconds"] = "200";
        builder.Services.AddApplication([PricingModule.ApplicationAssembly, CatalogModule.ApplicationAssembly]);
        builder.Services.AddSingleton<IDateTimeProvider, Clock>();
        builder.Services.AddPricingModule(builder.Configuration);
        builder.Services.AddDbContext<PricingDbContext>(options => options.AddInterceptors(interruption));
        builder.Services.AddCatalogModule(builder.Configuration);
        builder.Services.AddSingleton(Stub<ICatalogProductDirectoryApi>((method, _) =>
            method.Name == nameof(ICatalogProductDirectoryApi.LookupProductsAsync)
                ? Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>([new(productId, "Fixture product", "sku", 1, 100, 1, 25m, VendorId: vendorId)])
                : throw new NotSupportedException(method.Name)));
        builder.Services.AddSingleton(Stub<ICustomerStoreAccessApi>((method, _) =>
            method.Name == nameof(ICustomerStoreAccessApi.EnsurePricingScopeAsync) ? Task.FromResult(Result.Success()) : throw new NotSupportedException(method.Name)));
        builder.Services.AddSingleton(Stub<IFieldSalesApi>((method, _) => throw new NotSupportedException(method.Name)));
        builder.Services.AddSingleton(Stub<IStorageProvider>((method, args) =>
            method.Name is nameof(IStorageProvider.ToRelativePath) or nameof(IStorageProvider.ToPublicPath)
                ? args[0]?.ToString() ?? string.Empty : throw new NotSupportedException(method.Name)));
        builder.Services.AddMassTransit(registration =>
        {
            PricingModule.ConfigureConsumers(builder.Configuration)(registration, "test");
            CatalogModule.ConfigureConsumers(builder.Configuration)(registration, "test");
            registration.UsingRabbitMq((context, bus) => { bus.Host(new Uri(rabbit)); bus.ConfigureEndpoints(context); });
        });

        using IHost host = builder.Build();
        await using var sql = new SqlConnection(fixture.Connection);
        await sql.OpenAsync(ct);
        async Task<T> Send<T>(IRequest<T> request, CancellationToken? requestToken = null)
        {
            await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, requestToken ?? ct);
        }
        async Task<string> Version(string table, Guid id) =>
            Convert.ToBase64String((await sql.ExecuteScalarAsync<byte[]>(new CommandDefinition(
                $"SELECT RowVersion FROM pricing.{table} WHERE Id=@id;", new { id }, cancellationToken: ct)))!);
        async Task<int> Count(string statement, object? parameters = null) =>
            await sql.ExecuteScalarAsync<int>(new CommandDefinition(statement, parameters, cancellationToken: ct));

        await host.StartAsync(ct);
        try
        {
            var vendor = new CreateVendorCommand("Vendor fixture", "vendor-fixture", "vendor-create");
            Result<Guid>[] duplicates = await Task.WhenAll(Send(vendor), Send(vendor));
            Assert.All(duplicates, item => Assert.True(item.IsSuccess, item.Error.Code));
            vendorId = duplicates[0].Value;
            Assert.Equal(vendorId, duplicates[1].Value);
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM pricing.Vendors WHERE Id=@vendorId;", new { vendorId }));
            Assert.True((await Send(vendor with { Name = "conflicting" })).IsFailure);
            string currentVendorFingerprint = await sql.ExecuteScalarAsync<string>(new CommandDefinition(
                "SELECT Fingerprint FROM pricing.IdempotencyRecords WHERE IdempotencyKey=N'vendor-create';", cancellationToken: ct));
            Assert.StartsWith("v2:", currentVendorFingerprint, StringComparison.Ordinal);
            string legacyVendorFingerprint = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(string.Join('|', new object?[]
                { vendor.Name, vendor.Code, vendor.Phone, vendor.Address, vendor.EconomicCode, vendor.ImagePath, vendor.IsActive }
                    .Select(x => x?.ToString()?.Trim() ?? string.Empty)))));
            // Fixture-only: reconstruct a persisted pre-upgrade receipt with the exact original payload and key.
            Assert.Equal(1, await sql.ExecuteAsync(new CommandDefinition(
                "UPDATE pricing.IdempotencyRecords SET Fingerprint=@legacyVendorFingerprint WHERE IdempotencyKey=N'vendor-create';",
                new { legacyVendorFingerprint }, cancellationToken: ct)));
            Result<Guid>[] legacyReplays = await Task.WhenAll(Send(vendor), Send(vendor));
            Assert.All(legacyReplays, result => Assert.Equal(vendorId, result.Value));
            Assert.True((await Send(vendor with { Name = "conflicting legacy" })).IsFailure);
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM pricing.IdempotencyRecords WHERE IdempotencyKey=N'vendor-create' AND Fingerprint=@legacyVendorFingerprint AND CompletedAtUtc IS NOT NULL;", new { legacyVendorFingerprint }));
            Assert.Equal(1, await sql.ExecuteAsync(new CommandDefinition("""
                INSERT INTO pricing.IdempotencyRecords(Id,OperationName,ScopeKey,IdempotencyKey,Fingerprint,ResultVersion,CreatedAtUtc)
                VALUES(NEWID(),N'pricing-mutation',N'global',N'vendor-incomplete-v1',@legacyVendorFingerprint,1,SYSUTCDATETIME());
                """, new { legacyVendorFingerprint }, cancellationToken: ct)));
            Assert.True((await Send(vendor with { IdempotencyKey = "vendor-incomplete-v1" })).IsFailure);
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM pricing.IdempotencyRecords WHERE IdempotencyKey=N'vendor-incomplete-v1' AND CompletedAtUtc IS NULL AND ResourceId IS NULL;"));
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM pricing.Vendors WHERE Id=@vendorId;", new { vendorId }));
            Assert.True((await Send(new UpdateVendorCommand(vendorId, "Updated vendor", "vendor-fixture", true,
                await Version("Vendors", vendorId), "vendor-update"))).IsSuccess);
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM pricing.Vendors WHERE Id=@vendorId AND Name=N'Updated vendor';", new { vendorId }));
            var method = Guid.NewGuid();
            Guid branchId = (await Send(new CreateVendorBranchCommand(vendorId, "Branch", "branch-1", "branch-create", SupportedPaymentMethodIds: [method]))).Value;
            Assert.True((await Send(new UpdateVendorBranchCommand(branchId, vendorId, "Updated branch", "branch-1", true,
                await Version("VendorBranches", branchId), "branch-update", SupportedPaymentMethodIds: [method]))).IsSuccess);
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM pricing.VendorBranches WHERE Id=@branchId AND Name=N'Updated branch';", new { branchId }));

            var createOffer = new CreateVendorProductCommand(vendorId, branchId, productId, "offer-create", "sku-1", 1);
            interruption.FailAfterWrite = true;
            try
            {
                Assert.True((await Send(createOffer)).IsFailure);
                Assert.Equal(1, interruption.InterruptedWrites);
                await AssertOfferWriteRolledBack();
            }
            finally
            {
                interruption.FailAfterWrite = false;
            }

            using (var canceled = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                interruption.CancelAfterWrite = canceled;
                try
                {
                    await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Send(createOffer, canceled.Token));
                    Assert.Equal(2, interruption.InterruptedWrites);
                    await AssertOfferWriteRolledBack();
                }
                finally
                {
                    interruption.CancelAfterWrite = null;
                }
            }

            Guid offerId = (await Send(createOffer)).Value;
            Assert.Equal(offerId, (await Send(createOffer)).Value);
            await WaitProjectionAsync(sql, offerId, "sku-1", true, ct);
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM pricing.IdempotencyRecords WHERE IdempotencyKey=N'offer-create' AND ResourceId=@offerId AND ResultVersion=1 AND CompletedAtUtc IS NOT NULL;", new { offerId }));
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM pricing.OutboxMessages WHERE EventKind=1;"));

            async Task AssertOfferWriteRolledBack()
            {
                Assert.Equal(0, await Count("SELECT COUNT(*) FROM pricing.VendorProducts WHERE ProductId=@productId;", new { productId }));
                Assert.Equal(0, await Count("SELECT COUNT(*) FROM pricing.IdempotencyRecords WHERE IdempotencyKey=N'offer-create';"));
                Assert.Equal(0, await Count("SELECT COUNT(*) FROM pricing.OutboxMessages WHERE EventKind=1;"));
                Assert.Equal(0, await Count("SELECT COUNT(*) FROM catalog.InboxMessages;"));
            }
            Assert.True((await Send(new UpdateVendorProductCommand(offerId, branchId, productId, true, 2,
                await Version("VendorProducts", offerId), "offer-update", "sku-2"))).IsSuccess);
            await WaitProjectionAsync(sql, offerId, "sku-2", true, ct);

            var actor = Guid.NewGuid();
            DateTime effective = DateTime.UtcNow.AddDays(-1);
            var createPrice = new CreateVendorPriceCommand(offerId, 1, 100m, 60m, effective, "price-create", actor, CreatedByUserId: actor);
            Guid priceId = (await Send(createPrice)).Value;
            Assert.Equal(priceId, (await Send(createPrice)).Value);
            var otherActor = Guid.NewGuid();
            Result<Guid> priceActorConflict = await Send(createPrice with { UserId = otherActor, CreatedByUserId = otherActor });
            Assert.True(priceActorConflict.IsFailure);
            Assert.Equal(PricingErrors.IdempotencyConflict, priceActorConflict.Error);
            Assert.True((await Send(new UpdateVendorPriceCommand(priceId, offerId, 1, 110m, 65m, effective, true,
                await Version("VendorPrices", priceId), "price-update", actor))).IsSuccess);
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM pricing.VendorPrices WHERE Id=@priceId AND Price=110;", new { priceId }));
            await using (AsyncServiceScope scope = host.Services.CreateAsyncScope())
            {
                IPricingQueryApi query = scope.ServiceProvider.GetRequiredService<IPricingQueryApi>();
                Assert.Same(query, scope.ServiceProvider.GetRequiredService<IPricingOfferApi>());
                Assert.Contains(await query.GetVendorsAsync(ct), item => item.Id == vendorId);
                IReadOnlyList<PricingVendorListPrice> prices = await query.GetVendorListPricesAsync([new(productId, 2)], vendorId, cancellationToken: ct);
                Assert.Equal(110m, Assert.Single(prices).Price);
                await VerifyQueryRepositoriesAsync(scope.ServiceProvider, vendorId, branchId, productId, offerId, priceId, ct);
            }

            // Invalid version reserves but rolls back; no receipt or business change survives.
            Assert.True((await Send(new UpdateVendorPriceCommand(priceId, offerId, 1, 1m, 1m, effective, true,
                Convert.ToBase64String(new byte[8]), "stale-price", actor))).IsFailure);
            Assert.Equal(0, await Count("SELECT COUNT(*) FROM pricing.IdempotencyRecords WHERE IdempotencyKey=N'stale-price';"));
            Assert.True((await Send(new SetVendorPriceActivationCommand(priceId, false, await Version("VendorPrices", priceId), "price-archive"))).IsSuccess);
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM pricing.VendorPrices WHERE Id=@priceId AND IsActive=0;", new { priceId }));
            Assert.Equal(3, await Count("SELECT COUNT(*) FROM pricing.VendorPriceHistories WHERE VendorPriceId=@priceId;", new { priceId }));
            Assert.True((await Send(new ArchiveVendorProductCommand(offerId, await Version("VendorProducts", offerId), "offer-archive"))).IsSuccess);
            await WaitProjectionAsync(sql, offerId, "sku-2", false, ct);
            Assert.True((await Send(new ArchiveVendorBranchCommand(branchId, await Version("VendorBranches", branchId), "branch-archive"))).IsSuccess);

            // Exercise the real bulk command repositories, including all three domain events again.
            Guid importedBranchId = (await Send(new CreateVendorBranchCommand(vendorId, "Import branch", "branch-2", "import-branch"))).Value;
            Guid importedOfferId = Guid.NewGuid(), importedPriceId = Guid.NewGuid();
            var importOffer = new ImportVendorProductItem(importedOfferId, ImportVendorProductActions.Upsert,
                "import-offer", importedBranchId, productId, "import-sku", 1);
            Assert.True(Assert.Single((await Send(new ImportVendorProductsCommand([importOffer]))).Value.Results).Succeeded);
            await WaitProjectionAsync(sql, importedOfferId, "import-sku", true, ct);
            Assert.True(Assert.Single((await Send(new ImportVendorProductsCommand([importOffer with
                { Action = ImportVendorProductActions.Update, VendorSku = "import-sku-2", MinimumQuantity = 2 }]))).Value.Results).Succeeded);
            await WaitProjectionAsync(sql, importedOfferId, "import-sku-2", true, ct);
            var importPrice = new ImportVendorPriceItem(importedPriceId, ImportVendorPriceActions.Upsert, "import-price", importedOfferId,
                Price: 99m, UnitCost: 60m, ValidFromUtc: effective, CreatedByUserId: actor);
            Assert.True(Assert.Single((await Send(new ImportVendorPricesCommand([importPrice]))).Value.Results).Succeeded);
            Assert.True(Assert.Single((await Send(new ImportVendorPricesCommand([importPrice with
                { Action = ImportVendorPriceActions.Update, Price = 101m }]))).Value.Results).Succeeded);
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM pricing.VendorPrices WHERE Id=@importedPriceId AND Price=101;", new { importedPriceId }));
            Assert.True(Assert.Single((await Send(new ImportVendorPricesCommand([importPrice with
                { Action = ImportVendorPriceActions.Archive }]))).Value.Results).Succeeded);
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM pricing.VendorPrices WHERE Id=@importedPriceId AND IsActive=0;", new { importedPriceId }));
            Assert.True(Assert.Single((await Send(new ImportVendorProductsCommand([importOffer with
                { Action = ImportVendorProductActions.Archive }]))).Value.Results).Succeeded);
            await WaitProjectionAsync(sql, importedOfferId, "import-sku-2", false, ct);
            Assert.True((await Send(new ArchiveVendorBranchCommand(importedBranchId, await Version("VendorBranches", importedBranchId), "import-branch-archive"))).IsSuccess);
            Assert.True((await Send(new ArchiveVendorCommand(vendorId, await Version("Vendors", vendorId), "vendor-archive"))).IsSuccess);
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM pricing.Vendors WHERE Id=@vendorId AND IsActive=0;", new { vendorId }));
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM pricing.VendorBranches WHERE Id=@branchId AND IsActive=0;", new { branchId }));

            while (await Count("""
                SELECT COUNT(*) FROM pricing.OutboxMessages o
                INNER JOIN catalog.InboxMessages i ON i.EventId=o.EventId
                WHERE o.EventKind=1 AND o.Status IN (2,4) AND i.Status=3;
                """) < 6)
            {
                await Task.Delay(100, ct);
            }
            Assert.Equal(6, await Count("SELECT COUNT(*) FROM pricing.OutboxMessages WHERE EventKind=1 AND Status IN (2,4);"));
            Assert.Equal(0, await Count("SELECT COUNT(*) FROM pricing.OutboxMessages WHERE Status IN (0,1,3,5,6);"));
            Assert.Equal(0, await Count("SELECT COUNT(*) FROM catalog.InboxMessages WHERE Status<>3;"));

            var first = new CreateVendorCommand("Race first", "race-first", "race-vendor");
            var second = new CreateVendorCommand("Race second", "race-second", " RACE-VENDOR ");
            Result<Guid>[] raced = await Task.WhenAll(Send(first), Send(second));
            Result<Guid> winner = Assert.Single(raced, item => item.IsSuccess);
            Assert.Equal(PricingErrors.IdempotencyConflict, Assert.Single(raced, item => item.IsFailure).Error);
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM pricing.Vendors WHERE Code IN (N'RACE-FIRST', N'RACE-SECOND');"));
            Assert.Equal(1, await Count("SELECT COUNT(*) FROM pricing.IdempotencyRecords WHERE IdempotencyKey=N'race-vendor' AND ResourceId=@winnerId AND CompletedAtUtc IS NOT NULL;", new { winnerId = winner.Value }));
            Assert.Equal(winner.Value, (await Send(raced[0].IsSuccess ? first : second)).Value);

            await using var reader = new SqlConnection(fixture.Read);
            Assert.Equal(1, await reader.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(*) FROM pricing.Vendors WHERE Id=@vendorId;", new { vendorId }, cancellationToken: ct)));
            foreach (string mutation in new[] { "INSERT INTO pricing.Vendors(Id,Name) VALUES(NEWID(),N'denied');", "UPDATE pricing.Vendors SET Name=N'denied' WHERE Id=@vendorId;", "DELETE FROM pricing.Vendors WHERE Id=@vendorId;" })
            {
                SqlException denied = await Assert.ThrowsAsync<SqlException>(() => reader.ExecuteAsync(new CommandDefinition(mutation, new { vendorId }, cancellationToken: ct)));
                Assert.Equal(229, denied.Number);
            }
        }
        finally
        {
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await host.StopAsync(stop.Token);
        }
    }

    private static async Task VerifyQueryRepositoriesAsync(IServiceProvider services, Guid vendorId, Guid branchId, Guid productId, Guid offerId, Guid priceId, CancellationToken ct)
    {
        IVendorQueryRepository vendors = services.GetRequiredService<IVendorQueryRepository>();
        Assert.Contains(vendorId, await vendors.GetActiveVendorIdsAsync([vendorId], ct));
        Assert.Single(await vendors.GetActiveVendorOffersAsync(vendorId, [productId], ct));
        Assert.NotNull(await vendors.GetAdminVendorAsync(vendorId, ct));
        Assert.Single((await vendors.GetAdminVendorsAsync("Updated vendor", true, 1, 10, ct)).Rows);
        Assert.NotEmpty(await vendors.GetVendorDirectoryAsync(ct));
        Assert.True(await vendors.IsActiveVendorAsync(vendorId, ct));
        Assert.Contains(productId, await vendors.GetVendorProductIdsAsync(vendorId, ct));
        Assert.Single((await vendors.GetVendorsAsync("Updated vendor", 1, 10, ct)).Items);
        Assert.NotEmpty(await vendors.ListActiveVendorsAsync(ct));
        Assert.Single(await vendors.LookupVendorProfilesAsync([vendorId], ct));
        Assert.Single(await vendors.LookupVendorsAsync([vendorId], ct));
        Assert.Single(await vendors.SearchVendorsAsync("Updated vendor", null, null, 10, ct));

        IVendorBranchQueryRepository branches = services.GetRequiredService<IVendorBranchQueryRepository>();
        Assert.Single(await branches.GetActiveBranchProductIdsAsync([branchId], vendorId, [productId], ct));
        Assert.Single(await branches.GetActiveBranchProductsAsync([branchId], offerId, [productId], ct));
        Assert.NotNull((await branches.GetAdminVendorBranchAsync(branchId, ct)).Header);
        Assert.Single((await branches.GetAdminVendorBranchesAsync(new("Updated branch", vendorId, true, 10, 0), ct)).Rows);
        Assert.NotNull(await branches.GetBranchCoverageAsync(branchId, ct));
        Assert.NotEmpty(await branches.MatchBranchCoverageAsync(51.5m, 35.5m, ct));
        Assert.NotNull((await branches.GetVendorBranchMethodRestrictionsAsync(branchId, ct)).Header);
        Assert.Contains(productId, await branches.GetVendorBranchProductIdsAsync(branchId, ct));
        Assert.Single(await branches.LookupVendorBranchesAsync([branchId], ct));
        Assert.Contains(branchId, await branches.SearchVendorBranchIdsAsync("Updated branch", ct));
        Assert.Single(await branches.SearchVendorBranchesAsync(vendorId, "Updated branch", null, null, 10, ct));

        IVendorProductQueryRepository products = services.GetRequiredService<IVendorProductQueryRepository>();
        Assert.Single(await products.GetActiveVendorOwnersAsync([productId], ct));
        Assert.NotNull(await products.GetAdminVendorProductAsync(offerId, ct));
        Assert.Single((await products.GetAdminVendorProductsAsync("", [], vendorId, branchId, true, 1, 10, ct)).Rows);
        Assert.Single(await products.SearchAdminVendorProductsAsync(null, [], branchId, null, null, 10, ct));

        IVendorPriceQueryRepository prices = services.GetRequiredService<IVendorPriceQueryRepository>();
        Assert.NotNull(await prices.GetAdminVendorPriceAsync(priceId, ct));
        Assert.True(await prices.VendorPriceExistsAsync(priceId, ct));
        Assert.Equal(2, (await prices.GetAdminVendorPriceHistoryAsync(priceId, ct)).Count);
        Assert.Single((await prices.GetAdminVendorPricesAsync(new GetAdminVendorPricesQuery(1, 10, VendorProductId: offerId), null, [], [], [], 1, 10, ct)).Rows);

        IQuoteQueryRepository quotes = services.GetRequiredService<IQuoteQueryRepository>();
        DateTime now = DateTime.UtcNow;
        Assert.Equal(110m, (await quotes.ResolveAsync(offerId, 2, null, null, now, ct))?.Price);
        Assert.Equal(110m, Assert.Single(await quotes.ResolveManyAsync([new(offerId, 2)], null, null, now, ct)).Price);
        Assert.Single(await quotes.GetListOffersAsync([productId], vendorId, null, true, [branchId], ct));
        Assert.Equal(productId, (await quotes.LoadProductIdsAsync([offerId], ct))[offerId]);
        Assert.Single(await quotes.GetScopedOffersAsync([new(productId, branchId, vendorId)], ct));
        Assert.NotNull(await quotes.GetScopedRestrictionsAsync([branchId], ct));
        Assert.Single(await quotes.LoadOrderableBranchesAsync([branchId], ct));
        Assert.NotNull(await quotes.GetVerifiedOfferAsync(offerId, ct));
        Assert.NotNull(await quotes.GetVerifiedRestrictionsAsync(branchId, ct));
        Assert.Contains(offerId, (await quotes.GetVerifiedOffersAsync([offerId], ct)).Keys);
        Assert.NotNull(await quotes.GetVerifiedRestrictionsManyAsync([branchId], ct));
    }

    private static async Task WaitProjectionAsync(SqlConnection sql, Guid id, string sku, bool active, CancellationToken ct)
    {
        while (await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(*) FROM catalog.VendorProductReadModels WHERE VendorProductId=@id AND VendorSku=@sku AND IsActive=@active;
            """, new { id, sku, active }, cancellationToken: ct)) != 1)
        {
            await Task.Delay(100, ct);
        }
    }

    private static T Stub<T>(Func<MethodInfo, object?[], object?> invoke) where T : class
    {
        T dependency = DispatchProxy.Create<T, PublicApiStub>();
        ((PublicApiStub)(object)dependency).Handler = invoke;
        return dependency;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1852", Justification = "DispatchProxy generates the derived type.")]
    internal class PublicApiStub : DispatchProxy
    {
        public Func<MethodInfo, object?[], object?> Handler { get; set; } = null!;
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Handler(targetMethod!, args ?? []);
    }

    private sealed class Clock : IDateTimeProvider
    {
        public DateTime Now => UtcNow;
        public DateTime UtcNow => DateTime.UtcNow;
    }

    internal sealed class DatabaseFixture : IAsyncDisposable
    {
        private readonly SqlConnectionStringBuilder admin;
        private readonly string name = $"OrderProPricingAcceptance_{Guid.NewGuid():N}";
        private readonly string reader = $"pricing_read_{Guid.NewGuid():N}";
        private readonly string writer = $"pricing_write_{Guid.NewGuid():N}";
        private readonly string password = $"Fixture!{Guid.NewGuid():N}Z9";
        private DatabaseFixture(SqlConnectionStringBuilder admin) => this.admin = admin;
        public string Connection => new SqlConnectionStringBuilder(admin.ConnectionString) { InitialCatalog = name }.ConnectionString;
        public string Read => new SqlConnectionStringBuilder(Connection) { UserID = reader, Password = password }.ConnectionString;
        public string Write => new SqlConnectionStringBuilder(Connection) { UserID = writer, Password = password }.ConnectionString;
        public DbContextOptions<PricingDbContext> PricingOptions => new DbContextOptionsBuilder<PricingDbContext>()
            .UseSqlServer(Connection, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "pricing")).Options;
        public DbContextOptions<CatalogDbContext> CatalogOptions => new DbContextOptionsBuilder<CatalogDbContext>()
            .UseSqlServer(Connection, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "catalog")).Options;
        public static Task<DatabaseFixture> CreateAsync()
        {
            string? configured = Environment.GetEnvironmentVariable("ORDERPRO_PRICING_TEST_SQL");
            Assert.SkipWhen(string.IsNullOrWhiteSpace(configured), "Use a disposable local SQL Server instance.");
            var admin = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master" };
            Assert.StartsWith("127.0.0.1,", admin.DataSource, StringComparison.Ordinal);
            return Task.FromResult(new DatabaseFixture(admin));
        }
        public async Task CreatePrincipalsAsync(CancellationToken ct, bool includeCatalog = true)
        {
            await using var master = new SqlConnection(admin.ConnectionString);
            await master.ExecuteAsync(new CommandDefinition($"CREATE LOGIN [{reader}] WITH PASSWORD=N'{password}'; CREATE LOGIN [{writer}] WITH PASSWORD=N'{password}';", cancellationToken: ct));
            await using var database = new SqlConnection(Connection);
            await database.ExecuteAsync(new CommandDefinition($"""
                CREATE USER [{reader}] FOR LOGIN [{reader}]; CREATE USER [{writer}] FOR LOGIN [{writer}];
                GRANT SELECT ON SCHEMA::pricing TO [{reader}];
                DENY INSERT, UPDATE, DELETE ON SCHEMA::pricing TO [{reader}];
                GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::pricing TO [{writer}];
                """, cancellationToken: ct));
            if (includeCatalog)
            {
                await database.ExecuteAsync(new CommandDefinition($"""
                    GRANT SELECT ON SCHEMA::catalog TO [{reader}];
                    DENY INSERT, UPDATE, DELETE ON SCHEMA::catalog TO [{reader}];
                    GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::catalog TO [{writer}];
                    """, cancellationToken: ct));
            }
        }
        public async ValueTask DisposeAsync()
        {
            SqlConnection.ClearAllPools();
            await using var master = new SqlConnection(admin.ConnectionString);
            await master.ExecuteAsync(new CommandDefinition($"""
                IF DB_ID(N'{name}') IS NOT NULL BEGIN ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}]; END;
                IF SUSER_ID(N'{reader}') IS NOT NULL DROP LOGIN [{reader}];
                IF SUSER_ID(N'{writer}') IS NOT NULL DROP LOGIN [{writer}];
                """, cancellationToken: CancellationToken.None));
        }
    }
}
