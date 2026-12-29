using OrderPro.Modules.Catalog.Bootstrapper;
using Dapper;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Homepage.Commands.CreateHomepageSection;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.TaxRates.Commands.CreateTaxRate;
using OrderPro.Modules.Catalog.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.Modules.Catalog.Infrastructure;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.IntegrationTests;

public sealed class CatalogCommandTransactionSqlTests
{
    [Fact]
    public async Task Homepage_create_commits_and_replays_and_rolls_back_after_database_write()
    {
        if (Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_COMMAND_TEST_LOCALDB") != "1")
        {
            Assert.Skip("Enable the disposable LocalDB command transaction test.");
        }

        string connectionString = new SqlConnectionStringBuilder
        {
            DataSource = @"(localdb)\MSSQLLocalDB",
            InitialCatalog = $"OrderProCatalogCommand_{Guid.NewGuid():N}",
            IntegratedSecurity = true,
            TrustServerCertificate = true
        }.ConnectionString;
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = connectionString,
            ["ConnectionStrings:ReadDatabase"] = CatalogQueryTestServices.ReadPlaceholder(connectionString)
        };
        var interceptor = new AfterWriteInterceptor();
        await using ServiceProvider provider = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IDateTimeProvider, TestClock>()
            .AddApplication([Application.AssemblyReference.Assembly])
            .AddCatalogModule(configuration)
            .ConfigureDbContext<CatalogDbContext>(options => options.AddInterceptors(interceptor))
            .BuildServiceProvider();

        CancellationToken token = TestContext.Current.CancellationToken;
        await using AsyncServiceScope setup = provider.CreateAsyncScope();
        CatalogDbContext database = setup.ServiceProvider.GetRequiredService<CatalogDbContext>();
        try
        {
            IMigrator migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync("20261229122739_UnifyCatalogMessaging", token);
            var legacy = new CreateHomepageSectionCommand("Legacy", "Standard", 1, "legacy");
            var legacyId = Guid.NewGuid();
            var legacyResource = Guid.NewGuid();
            var duplicateId = Guid.NewGuid();
            string legacyFingerprint = IdempotencyFingerprint.Compute(legacy.Title, legacy.DisplayType,
                legacy.MaxProducts, legacy.CategoryId, legacy.SortOrder, legacy.IsActive, legacy.StartsAtUtc,
                legacy.EndsAtUtc, "", "", "", "");
            await using var oldDatabase = new SqlConnection(connectionString);
            await oldDatabase.ExecuteAsync(new CommandDefinition("""
                INSERT INTO catalog.MutationReceipts (Id, [Key], Fingerprint, ResourceId, CreatedAtUtc)
                VALUES (@legacyId, N'legacy', @legacyFingerprint, @legacyResource, @timestamp),
                       (@duplicateId, N'legacy', @legacyFingerprint, @legacyResource, @timestamp);
                """, new { legacyId, duplicateId, legacyFingerprint, legacyResource, timestamp = DateTime.UnixEpoch },
                cancellationToken: token));

            SqlException migrationError = await Assert.ThrowsAsync<SqlException>(() =>
                migrator.MigrateAsync(cancellationToken: token));
            Assert.Equal(51204, migrationError.Number);
            Assert.Equal(2, await oldDatabase.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM catalog.MutationReceipts;", cancellationToken: token)));
            await oldDatabase.ExecuteAsync(new CommandDefinition(
                "DELETE FROM catalog.MutationReceipts WHERE Id = @duplicateId;", new { duplicateId }, cancellationToken: token));
            await migrator.MigrateAsync(cancellationToken: token);

            Assert.Equal(legacyResource, (await SendAsync(legacy)).Value);
            Assert.Equal(CatalogErrors.IdempotencyConflict, (await SendAsync(legacy with { Title = "Different" })).Error);
            Assert.Equal(CatalogErrors.IdempotencyConflict,
                (await SendAsync(new CreateTaxRateCommand("VAT", 9, false, true, legacy.IdempotencyKey))).Error);
            Assert.Equal(1, await oldDatabase.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM catalog_messaging_archive.MutationReceipts WHERE Id = @legacyId;",
                new { legacyId }, cancellationToken: token)));
            var original = new CreateHomepageSectionCommand("Original", "Standard", 1, "original");

            Result<Guid> created = await SendAsync(original);
            Assert.True(created.IsSuccess, created.IsFailure ? created.Error.ToString() : null);
            Result<Guid> replay = await SendAsync(original);
            Assert.Equal(created.Value, replay.Value);

            var rejected = new CreateHomepageSectionCommand("Rollback", "Standard", 1, "rollback");
            interceptor.FailAfterWrite = true;
            Result<Guid> failed = await SendAsync(rejected);
            Assert.True(failed.IsFailure);
            Assert.Equal(HomepageSectionErrors.ConcurrencyConflict, failed.Error);
            Assert.Equal(1, interceptor.RejectedWrites);

            await using AsyncServiceScope verification = provider.CreateAsyncScope();
            CatalogDbContext reader = verification.ServiceProvider.GetRequiredService<CatalogDbContext>();
            HomepageSection section = Assert.Single(await reader.Set<HomepageSection>().AsNoTracking().ToListAsync(token));
            IdempotencyRecord[] receipts = await reader.Set<IdempotencyRecord>().AsNoTracking().ToArrayAsync(token);
            Assert.Equal(2, receipts.Length);
            IdempotencyRecord receipt = Assert.Single(receipts, row => row.IdempotencyKey == "original");
            IdempotencyRecord historical = Assert.Single(receipts, row => row.Id == legacyId);
            Assert.Equal(created.Value, section.Id);
            Assert.Equal(section.Id, receipt.ResourceId);
            Assert.Equal(legacyResource, historical.ResourceId);
            Assert.Equal(legacyFingerprint, historical.Fingerprint);
            Assert.Equal(DateTime.UnixEpoch, historical.CreatedAtUtc);
            Assert.Equal(historical.CreatedAtUtc, historical.CompletedAtUtc);
            Assert.Null(historical.ExpiresAtUtc);

            interceptor.FailAfterWrite = false;
            Result<Guid> retried = await SendAsync(rejected);
            Assert.True(retried.IsSuccess);
            Assert.Equal(retried.Value, (await SendAsync(rejected)).Value);

            var tax = new CreateTaxRateCommand("VAT", 9, false, true, "tax");
            Result<Guid> taxCreated = await SendAsync(tax);
            Assert.True(taxCreated.IsSuccess);
            Assert.Equal(taxCreated.Value, (await SendAsync(tax)).Value);

            CreateHomepageSectionCommand first = original with { Title = "First", IdempotencyKey = "race" };
            CreateHomepageSectionCommand second = first with { Title = "Second" };
            Result<Guid>[] raced = await Task.WhenAll(SendAsync(first), SendAsync(second));
            Result<Guid> winner = Assert.Single(raced, result => result.IsSuccess);
            Assert.Single(raced, result => result.IsFailure);
            CreateHomepageSectionCommand winningCommand = raced[0].IsSuccess ? first : second;
            CreateHomepageSectionCommand losingCommand = raced[0].IsSuccess ? second : first;
            Assert.Equal(winner.Value, (await SendAsync(winningCommand)).Value);
            Assert.Equal(CatalogErrors.IdempotencyConflict, (await SendAsync(losingCommand)).Error);

            IdempotencyRecord racedReceipt = await reader.Set<IdempotencyRecord>()
                .AsNoTracking().SingleAsync(row => row.IdempotencyKey == "race", token);
            Assert.Equal(winner.Value, racedReceipt.ResourceId);
            HomepageSection racedSection = await reader.Set<HomepageSection>()
                .AsNoTracking().SingleAsync(row => row.Title == "First" || row.Title == "Second", token);
            Assert.Equal(winner.Value, racedSection.Id);
        }
        finally
        {
            await database.Database.EnsureDeletedAsync(CancellationToken.None);
        }

        Assert.False(await database.Database.CanConnectAsync(token));

        async Task<Result<Guid>> SendAsync(IRequest<Result<Guid>> command)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ISender>().Send(command, token);
        }
    }

    private sealed class TestClock : IDateTimeProvider
    {
        public DateTime UtcNow => DateTime.UnixEpoch;
        public DateTime Now => UtcNow;
    }

    private sealed class AfterWriteInterceptor : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _raceReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _raceParticipants;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<IdempotencyRecord>()
                .Any(entry => entry.State == EntityState.Added && entry.Entity.IdempotencyKey == "race"))
            {
                if (Interlocked.Increment(ref _raceParticipants) == 2)
                {
                    _raceReady.TrySetResult();
                }

                await _raceReady.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            }

            return result;
        }

        public bool FailAfterWrite { get; set; }
        public int RejectedWrites { get; private set; }

        public override ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (FailAfterWrite && result > 0)
            {
                RejectedWrites++;
                throw new DbUpdateException("Injected failure after the database write.");
            }

            return ValueTask.FromResult(result);
        }
    }
}
