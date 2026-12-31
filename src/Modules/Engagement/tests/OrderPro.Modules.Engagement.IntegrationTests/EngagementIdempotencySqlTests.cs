using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Application.Campaigns.Commands.DeletePushCampaign;
using OrderPro.Modules.Engagement.Application.Promotions.Commands.ArchivePromotion;
using OrderPro.Modules.Engagement.Application.Promotions.Commands.CreatePromotion;
using OrderPro.Modules.Engagement.Application.Promotions.Commands.UpdatePromotion;
using OrderPro.Modules.Engagement.Bootstrapper;
using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Promotions;
using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.IntegrationTests;

public sealed class EngagementIdempotencySqlTests
{
    [Fact]
    public async Task Legacy_keys_retirement_replay_conflict_concurrent_mutation_and_rollback_use_shared_SQL_receipts()
    {
        string? server = Environment.GetEnvironmentVariable("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(server))
        {
            Assert.Skip("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER is not set.");
        }

        CancellationToken ct = TestContext.Current.CancellationToken;
        var connection = new SqlConnectionStringBuilder(server) { InitialCatalog = $"OrderPro_Engagement_Idem_{Guid.NewGuid():N}" };
        await using var principal = new EngagementSqlReadPrincipal(server, connection.InitialCatalog);
        await principal.CreateAsync(ct);
        using var config = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = connection.ConnectionString,
            ["ConnectionStrings:ReadDatabase"] = principal.ConnectionString
        };
        await using ServiceProvider provider = new ServiceCollection().AddLogging().AddEngagementModule(config).BuildServiceProvider();
        await using AsyncServiceScope setup = provider.CreateAsyncScope();
        EngagementDbContext db = setup.ServiceProvider.GetRequiredService<EngagementDbContext>();
        DateTime now = DateTime.UtcNow;
        Guid oldResource = Guid.NewGuid(), oldReceipt = Guid.NewGuid(), duplicate = Guid.NewGuid();
        const string legacyMigration = "20261231180133_UnifyEngagementInfrastructure";
        var legacy = new CreatePromotionCommand("OLD-MIGRATION", "Percent", 10, 0, 5, 0, now, now.AddDays(1), true, "legacy-key");
        string historical = HistoricalDigest(legacy.Code, PromotionValueKind.Percent, legacy.Value, legacy.MinimumAmount,
            legacy.UsageLimit, legacy.Budget, legacy.StartsAtUtc, legacy.EndsAtUtc, legacy.IsActive);

        try
        {
            await db.Database.MigrateAsync(legacyMigration, ct);
            await principal.GrantAsync(ct);
            await using SqlConnection sql = new(connection.ConnectionString);
            await sql.ExecuteAsync(new CommandDefinition("""
                INSERT [engagement].CampaignMutationReceipts (Id,IdempotencyKey,RequestFingerprint,ResourceId,Operation,CreatedAtUtc)
                VALUES (@oldReceipt,N'legacy-key',@historical,@oldResource,N'promotion-create',@now),
                    (@duplicate,N'LEGACY-KEY',@historical,@oldResource,N'promotion-create',@now);
                """, new { oldReceipt, duplicate, historical, oldResource, now }, cancellationToken: ct));
            Assert.Equal(51604, (await Assert.ThrowsAsync<SqlException>(() => db.Database.MigrateAsync(ct))).Number);
            await sql.ExecuteAsync(new CommandDefinition("DELETE [engagement].CampaignMutationReceipts WHERE Id=@duplicate",
                new { duplicate }, cancellationToken: ct));
            await db.Database.MigrateAsync(ct);
            Assert.False(db.Database.HasPendingModelChanges());
            Assert.Equal(oldResource, (await CreateAsync(legacy)).Value);
            Assert.Equal(oldResource, (await CreateAsync(legacy with { IdempotencyKey = " LEGACY-KEY " })).Value);
            Assert.Equal(EngagementErrors.IdempotencyConflict, (await CreateAsync(legacy with { Value = 11 })).Error);
            Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT COUNT(*) FROM [engagement].IdempotencyRecords WHERE Id=@oldReceipt AND ResourceId=@oldResource
                    AND Fingerprint=@historical AND ResultVersion=1 AND CompletedAtUtc=CreatedAtUtc;
                """, new { oldReceipt, oldResource, historical }, cancellationToken: ct)));
            await db.Database.MigrateAsync(legacyMigration, ct);
            Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT COUNT(*) FROM [engagement].CampaignMutationReceipts WHERE Id=@oldReceipt AND Operation=N'promotion-create';
                """, new { oldReceipt }, cancellationToken: ct)));
            await db.Database.MigrateAsync(ct);

            CreatePromotionCommand fresh = legacy with { Code = "NEW-RECEIPT", IdempotencyKey = "new-key" };
            Result<Guid> created = await CreateAsync(fresh);
            Assert.True(created.IsSuccess);
            Assert.Equal(created.Value, (await CreateAsync(fresh)).Value);
            Assert.Equal(EngagementErrors.IdempotencyConflict, (await CreateAsync(fresh with { Value = 12 })).Error);
            string rowVersion = await PromotionVersionAsync(created.Value);
            var updated = new UpdatePromotionCommand(created.Value, fresh.Code, fresh.ValueKind, 12, 0, 5, 0,
                fresh.StartsAtUtc, fresh.EndsAtUtc, true, "update-key", rowVersion);
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                Assert.True((await ActivatorUtilities.CreateInstance<UpdatePromotionCommandHandler>(scope.ServiceProvider).Handle(updated, ct)).IsSuccess);
            }
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                Assert.True((await ActivatorUtilities.CreateInstance<UpdatePromotionCommandHandler>(scope.ServiceProvider).Handle(updated, ct)).IsSuccess);
            }
            var archive = new ArchivePromotionCommand(created.Value, await PromotionVersionAsync(created.Value), "archive-key");
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                Assert.True((await ActivatorUtilities.CreateInstance<ArchivePromotionCommandHandler>(scope.ServiceProvider).Handle(archive, ct)).IsSuccess);
            }
            Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT COUNT(*) FROM [engagement].Promotions WHERE Id=@id AND Value=12 AND IsActive=0;
                """, new { id = created.Value }, cancellationToken: ct)));

            // Both callers have already staged different CLR instances before reservation;
            // only the owner saves. The loser must not flush or retain its staged entity.
            IdempotencyExecution<EngagementWriteModule, Result<Guid>> operation = EngagementIdempotencyOperations.Mutation("race-key", HistoricalDigest("race"));
            async Task<EngagementMutationCommit> RaceAsync()
            {
                await using AsyncServiceScope scope = provider.CreateAsyncScope();
                IServiceProvider sp = scope.ServiceProvider;
                Promotion promotion = Promotion.Create("RACE", PromotionValueKind.Percent, 5, 0, 0, 0, now, now.AddDays(1)).Value;
                sp.GetRequiredService<IPromotionCommandRepository>().Add(promotion);
                EngagementMutationCommit result = await sp.GetRequiredService<IEngagementMutationCommitter>().CommitAsync(
                    operation, promotion.Id, now, PromotionErrors.ConcurrencyConflict, PromotionErrors.CodeAlreadyExists, ct);
                if (!result.Applied)
                {
                    Assert.Empty(sp.GetRequiredService<EngagementDbContext>().ChangeTracker.Entries());
                }
                return result;
            }

            EngagementMutationCommit[] race = await Task.WhenAll(RaceAsync(), RaceAsync());
            Assert.All(race, result => Assert.True(result.Result.IsSuccess));
            Assert.Single(race, result => result.Applied);
            Assert.Equal(race[0].Result.Value, race[1].Result.Value);
            Assert.Equal(1, await sql.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM [engagement].Promotions WHERE Code=N'RACE'", cancellationToken: ct)));

            // Failed aggregate save cannot leave a reserved or completed receipt.
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                IServiceProvider sp = scope.ServiceProvider;
                Promotion collision = Promotion.Create(new string('X', 81), PromotionValueKind.Percent, 5, 0, 0, 0, now, now.AddDays(1)).Value;
                sp.GetRequiredService<IPromotionCommandRepository>().Add(collision);
                EngagementMutationCommit failure = await sp.GetRequiredService<IEngagementMutationCommitter>().CommitAsync(
                    EngagementIdempotencyOperations.Mutation("retryable-key", HistoricalDigest("rollback")),
                    collision.Id, now, PromotionErrors.ConcurrencyConflict, PromotionErrors.CodeAlreadyExists, ct);
                Assert.True(failure.Result.IsFailure);
            }
            Assert.Equal(0, await sql.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM [engagement].IdempotencyRecords WHERE IdempotencyKey=N'retryable-key'", cancellationToken: ct)));
            Assert.True((await CreateAsync(fresh with { Code = "RECOVERED", IdempotencyKey = "retryable-key" })).IsSuccess);

            PushCampaign campaign = PushCampaign.Create(Guid.NewGuid(), "Fixture", "Fixture body",
                CampaignAudienceKind.All, "/", null, now).Value;
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                IServiceProvider sp = scope.ServiceProvider;
                sp.GetRequiredService<IPushCampaignCommandRepository>().Add(campaign);
                EngagementMutationCommit committed = await sp.GetRequiredService<IEngagementMutationCommitter>().CommitAsync(
                    EngagementIdempotencyOperations.Mutation("campaign-key", HistoricalDigest("campaign")),
                    campaign.Id, now, CampaignErrors.ConcurrencyConflict, CampaignErrors.OperationConflict, ct);
                Assert.True(committed.Applied);
            }
            var delete = new DeletePushCampaignCommand(campaign.Id, Convert.ToBase64String(campaign.RowVersion), "delete-key");
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                Assert.True((await ActivatorUtilities.CreateInstance<DeletePushCampaignCommandHandler>(scope.ServiceProvider).Handle(delete, ct)).IsSuccess);
            }
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                Assert.True((await ActivatorUtilities.CreateInstance<DeletePushCampaignCommandHandler>(scope.ServiceProvider).Handle(delete, ct)).IsSuccess);
            }
            Assert.Equal(0, await sql.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM [engagement].IdempotencyRecords WHERE IdempotencyKey=N'campaign-key'", cancellationToken: ct)));
            Assert.True((await CreateAsync(fresh with { Code = "REUSED-KEY", IdempotencyKey = "campaign-key" })).IsSuccess);
            Assert.Equal(51607, (await Assert.ThrowsAsync<SqlException>(() => db.Database.MigrateAsync(legacyMigration, ct))).Number);
            Assert.Equal(0, await sql.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM [engagement].IdempotencyRecords WHERE CompletedAtUtc IS NULL", cancellationToken: ct)));
        }
        finally
        {
            SqlConnection.ClearAllPools();
            await db.Database.EnsureDeletedAsync(CancellationToken.None);
        }

        async Task<Result<Guid>> CreateAsync(CreatePromotionCommand command)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            return await ActivatorUtilities.CreateInstance<CreatePromotionCommandHandler>(scope.ServiceProvider).Handle(command, ct);
        }

        async Task<string> PromotionVersionAsync(Guid id)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            Promotion row = await scope.ServiceProvider.GetRequiredService<EngagementDbContext>()
                .Set<Promotion>().AsNoTracking().SingleAsync(item => item.Id == id, ct);
            return Convert.ToBase64String(row.RowVersion);
        }
    }

    private static string HistoricalDigest(params object?[] values) =>
        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(string.Join('|', values.Select(x => x?.ToString()?.Trim() ?? string.Empty)))));
}
