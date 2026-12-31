using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.IntegrationTests;

public sealed class EngagementMessagingMigrationSqlTests
{
    [Fact]
    public async Task Unresolved_legacy_work_blocks_cutover_and_terminal_history_survives_round_trip()
    {
        string? server = Environment.GetEnvironmentVariable("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(server))
        {
            Assert.Skip("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER is not set.");
        }

        CancellationToken ct = TestContext.Current.CancellationToken;
        var connection = new SqlConnectionStringBuilder(server)
        {
            InitialCatalog = $"OrderPro_Engagement_Messaging_{Guid.NewGuid():N}"
        };
        DbContextOptions<EngagementDbContext> options = new DbContextOptionsBuilder<EngagementDbContext>()
            .UseSqlServer(connection.ConnectionString).Options;
        await using var db = new EngagementDbContext(options);
        const string legacy = "20261227120000_DeactivateInvalidVolumeSchemes";
        Guid outbox = Guid.NewGuid(), inbox = Guid.NewGuid(), extra = Guid.NewGuid();

        try
        {
            await db.Database.MigrateAsync(legacy, ct);
            await using SqlConnection sql = new(connection.ConnectionString);
            await sql.ExecuteAsync(new CommandDefinition("""
                INSERT [engagement].OutboxMessages (Id, Type, Content, OccurredOnUtc)
                VALUES (@outbox, N'legacy-outgoing', N'{"preserve":1}', SYSUTCDATETIME());
                INSERT [engagement].InboxMessages (Id, Type, Content, OccurredOnUtc)
                VALUES (@inbox, N'legacy-incoming', N'{"preserve":2}', SYSUTCDATETIME());
                """, new { outbox, inbox }, cancellationToken: ct));
            Assert.Equal(51601, (await Assert.ThrowsAsync<SqlException>(() => db.Database.MigrateAsync(ct))).Number);
            await sql.ExecuteAsync(new CommandDefinition("""
                UPDATE [engagement].OutboxMessages SET ProcessedOnUtc=SYSUTCDATETIME() WHERE Id=@outbox;
                INSERT [engagement].OutboxMessageConsumers VALUES (@outbox, N'legacy-handler');
                """, new { outbox }, cancellationToken: ct));
            Assert.Equal(51602, (await Assert.ThrowsAsync<SqlException>(() => db.Database.MigrateAsync(ct))).Number);
            await sql.ExecuteAsync(new CommandDefinition("""
                UPDATE [engagement].InboxMessages SET ProcessedOnUtc=SYSUTCDATETIME() WHERE Id=@inbox;
                INSERT [engagement].InboxMessageConsumers VALUES (@inbox, N'legacy-handler');
                """, new { inbox }, cancellationToken: ct));
            await db.Database.MigrateAsync(ct);
            Assert.False(db.Database.HasPendingModelChanges());
            async Task VerifyTerminal()
            {
                int count = await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                    SELECT
                        (SELECT COUNT(*) FROM [engagement].OutboxMessages
                         WHERE Id=@outbox AND EventId=Id AND Status=2 AND Content=N'{"preserve":1}')
                        +(SELECT COUNT(*) FROM [engagement].InboxMessages
                          WHERE Id=@inbox AND MessageId=Id AND Status=3 AND Content=N'{"preserve":2}')
                        +(SELECT COUNT(*) FROM [engagement_messaging_archive].OutboxMessageConsumers
                          WHERE OutboxMessageId=@outbox AND Name=N'legacy-handler')
                        +(SELECT COUNT(*) FROM [engagement_messaging_archive].InboxMessageConsumers
                          WHERE InboxMessageId=@inbox AND Name=N'legacy-handler');
                    """, new { outbox, inbox }, cancellationToken: ct));
                Assert.Equal(4, count);
            }

            await VerifyTerminal();
            await db.Database.MigrateAsync(legacy, ct);
            Assert.Equal(2, await sql.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT (SELECT COUNT(*) FROM [engagement].OutboxMessageConsumers WHERE OutboxMessageId=@outbox)
                    +(SELECT COUNT(*) FROM [engagement].InboxMessageConsumers WHERE InboxMessageId=@inbox);
                """, new { outbox, inbox }, cancellationToken: ct)));
            await db.Database.MigrateAsync(ct);
            await VerifyTerminal();
            await sql.ExecuteAsync(new CommandDefinition("""
                INSERT [engagement].OutboxMessages (Id, Type, Content, OccurredOnUtc, EventId, EventKind, Status)
                VALUES (@extra, N'synthetic', N'{}', SYSUTCDATETIME(), @extra, 0, 2);
                """, new { extra }, cancellationToken: ct));
            Assert.Equal(51603, (await Assert.ThrowsAsync<SqlException>(() => db.Database.MigrateAsync(legacy, ct))).Number);
        }
        finally
        {
            SqlConnection.ClearAllPools();
            await db.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }
}
