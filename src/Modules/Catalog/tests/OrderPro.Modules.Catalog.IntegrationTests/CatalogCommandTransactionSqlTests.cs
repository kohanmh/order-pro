using System.Security.Cryptography;
using System.Text;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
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
    public void Structured_fingerprint_preserves_field_boundaries_and_command_identity()
    {
        string first = CatalogOperations.Fingerprint("create", "a|b", "c");
        string second = CatalogOperations.Fingerprint("create", "a", "b|c");

        Assert.NotEqual(first, second);
        Assert.NotEqual(first, CatalogOperations.Fingerprint("update", "a|b", "c"));
    }

    [Fact]
    public async Task Homepage_create_commits_and_replays_and_rolls_back_after_database_write()
    {
        string? isolatedSql = Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_COMMAND_TEST_SQL");
        if (isolatedSql is null && Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_COMMAND_TEST_LOCALDB") != "1")
        {
            Assert.Skip("Configure isolated SQL Server or enable the disposable LocalDB command transaction test.");
        }

        string connectionString = new SqlConnectionStringBuilder(isolatedSql ?? @"Server=(localdb)\MSSQLLocalDB;Integrated Security=true")
        {
            InitialCatalog = $"OrderProCatalogCommand_{Guid.NewGuid():N}",
            TrustServerCertificate = true
        }.ConnectionString;
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = connectionString,
            ["ConnectionStrings:ReadDatabase"] = CatalogQueryTestServices.ReadPlaceholder(connectionString)
        };
        var interceptor = new AfterWriteInterceptor();
        var actor = Guid.NewGuid();
        var otherActor = Guid.NewGuid();
        await using ServiceProvider provider = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IDateTimeProvider, TestClock>()
            .AddApplication([System.Reflection.Assembly.Load("OrderPro.Modules.Catalog.Application")])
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
            object?[] legacyFields = [legacy.Title, legacy.DisplayType, legacy.MaxProducts, legacy.CategoryId,
                legacy.SortOrder, legacy.IsActive, legacy.StartsAtUtc, legacy.EndsAtUtc, "", "", "", ""];
            string legacyFingerprint = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
                string.Join('|', legacyFields.Select(field => field?.ToString()?.Trim() ?? string.Empty)))));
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

            Assert.Equal(CatalogErrors.IdempotencyConflict, (await SendAsync(legacy)).Error);
            Assert.Equal(CatalogErrors.IdempotencyConflict, (await SendAsync(legacy, otherActor)).Error);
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
            Assert.Equal(CatalogErrors.IdempotencyConflict, (await SendAsync(original, otherActor)).Error);
            Assert.Equal(CatalogErrors.IdempotencyConflict, (await SendAsync(original, Guid.Empty)).Error);
            Assert.Equal(CatalogErrors.IdempotencyConflict, (await SendAsync(original with { Title = "Different" })).Error);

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
            Assert.StartsWith("v2:", receipt.Fingerprint);
            Assert.Empty(await reader.Set<OutboxMessage>().AsNoTracking().ToListAsync(token));
            Assert.Equal(legacyResource, historical.ResourceId);
            Assert.Equal(legacyFingerprint, historical.Fingerprint);
            Assert.Equal(DateTime.UnixEpoch, historical.CreatedAtUtc);
            Assert.Equal(historical.CreatedAtUtc, historical.CompletedAtUtc);
            Assert.Null(historical.ExpiresAtUtc);

            interceptor.FailAfterWrite = false;
            Result<Guid> retried = await SendAsync(rejected);
            Assert.True(retried.IsSuccess);
            Assert.Equal(retried.Value, (await SendAsync(rejected)).Value);
            OutboxMessage message = Assert.Single(await reader.Set<OutboxMessage>().AsNoTracking().ToListAsync(token));
            Assert.Equal(retried.Value, message.Id);

            var canceled = new CreateHomepageSectionCommand("Canceled", "Standard", 1, "canceled");
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
            interceptor.CancelAfterWrite = cancellation;
            try
            {
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => SendAsync(canceled, requestToken: cancellation.Token));
                Assert.True(cancellation.IsCancellationRequested);
            }
            finally
            {
                interceptor.CancelAfterWrite = null;
            }

            Assert.False(await reader.Set<HomepageSection>().AnyAsync(row => row.Title == "Canceled", token));
            Assert.False(await reader.Set<IdempotencyRecord>().AnyAsync(row => row.IdempotencyKey == "canceled", token));
            Assert.Equal(1, await reader.Set<OutboxMessage>().CountAsync(token));
            Result<Guid> afterCancellation = await SendAsync(canceled);
            Assert.True(afterCancellation.IsSuccess);
            Assert.Equal(afterCancellation.Value, (await SendAsync(canceled)).Value);
            Assert.Equal(1, await reader.Set<HomepageSection>().CountAsync(row => row.Title == "Canceled", token));
            Assert.Equal(1, await reader.Set<IdempotencyRecord>().CountAsync(row => row.IdempotencyKey == "canceled", token));
            Assert.Equal(1, await reader.Set<OutboxMessage>().CountAsync(row => row.Id == afterCancellation.Value, token));

            var tax = new CreateTaxRateCommand("VAT", 9, false, true, "tax");
            Result<Guid> taxCreated = await SendAsync(tax);
            Assert.True(taxCreated.IsSuccess);
            Assert.Equal(taxCreated.Value, (await SendAsync(tax)).Value);

            CreateHomepageSectionCommand first = original with { Title = "First", IdempotencyKey = "race" };
            CreateHomepageSectionCommand second = first with { Title = "Second" };
            Result<Guid>[] raced = await Task.WhenAll(SendAsync(first), SendAsync(second, otherActor));
            Result<Guid> winner = Assert.Single(raced, result => result.IsSuccess);
            Assert.Single(raced, result => result.IsFailure);
            CreateHomepageSectionCommand winningCommand = raced[0].IsSuccess ? first : second;
            CreateHomepageSectionCommand losingCommand = raced[0].IsSuccess ? second : first;
            Assert.Equal(winner.Value, (await SendAsync(winningCommand, raced[0].IsSuccess ? actor : otherActor)).Value);
            Assert.Equal(CatalogErrors.IdempotencyConflict, (await SendAsync(losingCommand, raced[0].IsSuccess ? otherActor : actor)).Error);

            IdempotencyRecord racedReceipt = await reader.Set<IdempotencyRecord>()
                .AsNoTracking().SingleAsync(row => row.IdempotencyKey == "race", token);
            Assert.Equal(winner.Value, racedReceipt.ResourceId);
            HomepageSection racedSection = await reader.Set<HomepageSection>()
                .AsNoTracking().SingleAsync(row => row.Title == "First" || row.Title == "Second", token);
            Assert.Equal(winner.Value, racedSection.Id);

            CreateHomepageSectionCommand same = original with { Title = "Same actor", IdempotencyKey = "same-race" };
            Task<Result<Guid>> firstDuplicate = SendAsync(same);
            Task<Result<Guid>> secondDuplicate;
            try
            {
                await interceptor.OwnerReserved.Task.WaitAsync(TimeSpan.FromSeconds(10), token);
                secondDuplicate = SendAsync(same);
                await Task.Delay(100, token);
                Assert.False(secondDuplicate.IsCompleted);
            }
            finally
            {
                interceptor.ReleaseOwner.TrySetResult();
            }

            Result<Guid>[] duplicates = await Task.WhenAll(firstDuplicate, secondDuplicate);
            Assert.All(duplicates, result => Assert.True(result.IsSuccess));
            Assert.Equal(duplicates[0].Value, duplicates[1].Value);
            Assert.Equal(1, await reader.Set<HomepageSection>().AsNoTracking()
                .CountAsync(row => row.Title == "Same actor", token));
            Assert.Equal(1, await reader.Set<IdempotencyRecord>().AsNoTracking()
                .CountAsync(row => row.IdempotencyKey == "same-race", token));
        }
        finally
        {
            await database.Database.EnsureDeletedAsync(CancellationToken.None);
        }

        Assert.False(await database.Database.CanConnectAsync(token));

        async Task<Result<Guid>> SendAsync(IRequest<Result<Guid>> command, Guid? actorOverride = null,
            CancellationToken? requestToken = null)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IHttpContextAccessor accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
            accessor.HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim("sub", (actorOverride ?? actor).ToString("D"))], "test"))
            };
            try
            {
                return await scope.ServiceProvider.GetRequiredService<ISender>().Send(command, requestToken ?? token);
            }
            finally
            {
                accessor.HttpContext = null;
            }
        }
    }

    private sealed class TestClock : IDateTimeProvider
    {
        public DateTime UtcNow => DateTime.UnixEpoch;
        public DateTime Now => UtcNow;
    }

    private sealed class AfterWriteInterceptor : SaveChangesInterceptor
    {
        public TaskCompletionSource OwnerReserved { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ReleaseOwner { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var db = (CatalogDbContext)eventData.Context!;
            IdempotencyRecord? rollbackReceipt = db.ChangeTracker.Entries<IdempotencyRecord>()
                .Where(entry => entry.State == EntityState.Modified && entry.Entity.IdempotencyKey is "rollback" or "canceled")
                .Select(entry => entry.Entity).SingleOrDefault();
            if (rollbackReceipt?.ResourceId is Guid resourceId)
            {
                // This command has no production event. Stage a test message in the same EF save.
                db.Set<OutboxMessage>().Add(new OutboxMessage
                {
                    Id = resourceId,
                    Type = "test.catalog.atomicity",
                    Content = "{}",
                    OccurredOnUtc = DateTime.UnixEpoch
                });
            }

            if (db.ChangeTracker.Entries<IdempotencyRecord>().Any(entry =>
                entry.State == EntityState.Modified && entry.Entity.IdempotencyKey == "same-race"))
            {
                OwnerReserved.TrySetResult();
                await ReleaseOwner.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            }

            return result;
        }

        public bool FailAfterWrite { get; set; }
        public CancellationTokenSource? CancelAfterWrite { get; set; }
        public int RejectedWrites { get; private set; }

        public override async ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (FailAfterWrite && result > 0)
            {
                RejectedWrites++;
                throw new DbUpdateException("Injected failure after the database write.");
            }

            if (result > 0 && CancelAfterWrite is { } cancellation)
            {
                await cancellation.CancelAsync();
                cancellationToken.ThrowIfCancellationRequested();
            }

            return result;
        }
    }
}
