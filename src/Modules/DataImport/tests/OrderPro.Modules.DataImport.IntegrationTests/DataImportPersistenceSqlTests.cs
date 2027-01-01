using System.Text.RegularExpressions;
using Dapper;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.DataImport.Application.Abstractions.Data;
using OrderPro.Modules.DataImport.Application.ImportBatches.Commands.CreateImportBatch;
using OrderPro.Modules.DataImport.Application.ImportBatches.Commands.UpdateImportBatch;
using OrderPro.Modules.DataImport.Application.ImportRecords.Commands.CreateImportRecord;
using OrderPro.Modules.DataImport.Application.ImportRecords.Commands.UpdateImportRecord;
using OrderPro.Modules.DataImport.Application.SyncCheckpoints.Commands.CreateSyncCheckpoint;
using OrderPro.Modules.DataImport.Application.SyncCheckpoints.Commands.UpdateSyncCheckpoint;
using OrderPro.Modules.DataImport.Domain.ImportBatches;
using OrderPro.Modules.DataImport.Domain.ImportRecords;
using OrderPro.Modules.DataImport.Domain.SyncCheckpoints;
using OrderPro.Modules.DataImport.Infrastructure.Database;

namespace OrderPro.Modules.DataImport.IntegrationTests;

public sealed class DataImportPersistenceSqlTests
{
    [Fact]
    public async Task Actual_six_commands_persist_and_read_back_native_keys_updates_and_cleanup()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using DataImportSqlFixture fixture = await DataImportSqlFixture.CreateAsync(ct);
        await using ServiceProvider provider = fixture.CreateProvider();
        await DataImportSqlFixture.MigrateDataImportAsync(provider, ct);
        await fixture.GrantTargetReaderAsync(ct);
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IUnitOfWork owner = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            DataImportDbContext db = scope.ServiceProvider.GetRequiredService<DataImportDbContext>();
            await using (Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(ct))
            {
                Assert.Throws<InvalidOperationException>(owner.ReleaseCommittedTracking);
            }
            scope.ServiceProvider.GetRequiredService<IImportBatchCommandRepository>().Add(ImportBatch.Create("test", "Brands", "not-committed", DateTime.UtcNow).Value);
            Assert.Throws<InvalidOperationException>(owner.ReleaseCommittedTracking);
        }
        string publication = Guid.NewGuid().ToString();
        Guid batch = (await SendAsync(provider, new CreateImportBatchCommand("fixture", "Brands", publication), ct)).Value;
        Assert.True((await SendAsync(provider, new UpdateImportBatchCommand(batch, ImportBatchStatus.Processing), ct)).IsSuccess);
        long record = (await SendAsync(provider, new CreateImportRecordCommand(batch, "external", "{}", "version"), ct)).Value;
        // Existing unique (BatchId, ExternalId) is authoritative; rollback the parent counter on a duplicate.
        Result<long> duplicateRecord = await SendAsync(provider, new CreateImportRecordCommand(batch, "external", "{\"different\":true}", "version"), ct);
        Assert.True(duplicateRecord.IsFailure);
        // Two independently loaded tracked record instances compete using the existing SQL rowversion.
        await using (AsyncServiceScope scope1 = provider.CreateAsyncScope())
        await using (AsyncServiceScope scope2 = provider.CreateAsyncScope())
        {
            ImportRecord left = Assert.IsType<ImportRecord>(await scope1.ServiceProvider.GetRequiredService<IImportRecordCommandRepository>().GetByIdAsync(record, ct));
            ImportRecord right = Assert.IsType<ImportRecord>(await scope2.ServiceProvider.GetRequiredService<IImportRecordCommandRepository>().GetByIdAsync(record, ct));
            Assert.True(left.MarkProcessing().IsSuccess);
            Assert.True(right.MarkProcessing().IsSuccess);
            Assert.True((await scope1.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveAsync(ImportRecordErrors.ConcurrentUpdate, ImportRecordErrors.ConcurrentUpdate, ct)).IsSuccess);
            Result conflict = await scope2.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveAsync(ImportRecordErrors.ConcurrentUpdate, ImportRecordErrors.ConcurrentUpdate, ct);
            Assert.True(conflict.IsFailure);
            Assert.Equal(ImportRecordErrors.ConcurrentUpdate.Code, conflict.Error.Code);
        }
        long checkpoint = (await SendAsync(provider, new CreateSyncCheckpointCommand("fixture", "Brands", publication, 2), ct)).Value;
        Result<long> replay = await SendAsync(provider, new CreateSyncCheckpointCommand("fixture", "Brands", publication, 2), ct);
        Assert.True(replay.IsFailure);
        Assert.Equal(SyncCheckpointErrors.AlreadyExists.Code, replay.Error.Code);

        Assert.True((await SendAsync(provider, new UpdateImportRecordCommand(record, ImportRecordStatus.Processing), ct)).IsSuccess);
        Assert.True((await SendAsync(provider, new UpdateImportRecordCommand(record, ImportRecordStatus.Processing), ct)).IsSuccess);
        Assert.True((await SendAsync(provider, new UpdateImportRecordCommand(record, ImportRecordStatus.Succeeded), ct)).IsSuccess);
        Assert.True((await SendAsync(provider, new UpdateSyncCheckpointCommand(checkpoint, "external", 1, 1, SyncCheckpointStatus.Processing), ct)).IsSuccess);
        Assert.True((await SendAsync(provider, new UpdateSyncCheckpointCommand(checkpoint, null, 1, 1, SyncCheckpointStatus.Completed), ct)).IsSuccess);
        Assert.True((await SendAsync(provider, new UpdateImportBatchCommand(batch, ImportBatchStatus.Completed), ct)).IsSuccess);

        await using var verify = new SqlConnection(fixture.TargetReadConnection);
        await verify.OpenAsync(ct);
        Assert.Equal((int)ImportRecordStatus.Succeeded, await verify.QuerySingleAsync<int>("SELECT Status FROM dataimport.ImportRecords WHERE Id=@record;", new { record }));
        Assert.Equal(1, await verify.QuerySingleAsync<int>("SELECT Attempts FROM dataimport.ImportRecords WHERE Id=@record;", new { record }));
        Assert.Equal("external", await verify.QuerySingleAsync<string>("SELECT LastProcessedId FROM dataimport.SyncCheckpoints WHERE Id=@checkpoint;", new { checkpoint }));
        Assert.Equal((int)SyncCheckpointStatus.Completed, await verify.QuerySingleAsync<int>("SELECT Status FROM dataimport.SyncCheckpoints WHERE Id=@checkpoint;", new { checkpoint }));
        Assert.Equal(1, await verify.QuerySingleAsync<int>("SELECT COUNT(*) FROM dataimport.SyncCheckpoints WHERE PublicationBatchId=@publication;", new { publication }));
        Assert.Equal((int)ImportBatchStatus.Completed, await verify.QuerySingleAsync<int>("SELECT Status FROM dataimport.ImportBatches WHERE Id=@batch;", new { batch }));
        Assert.Equal(1, await verify.QuerySingleAsync<int>("SELECT TotalRecords FROM dataimport.ImportBatches WHERE Id=@batch;", new { batch }));
        Assert.True((await SendAsync(provider, new CreateImportRecordCommand(batch, "not-allowed", "{}"), ct)).IsFailure);
        Assert.Equal(1, await verify.QuerySingleAsync<int>("SELECT COUNT(*) FROM dataimport.ImportRecords WHERE BatchId=@batch;", new { batch }));
        SqlException denied = await Assert.ThrowsAsync<SqlException>(() => verify.ExecuteAsync("UPDATE dataimport.ImportRecords SET Attempts=10 WHERE Id=@record;", new { record }));
        Assert.Equal(229, denied.Number);

        // Physical deletion is fixture cleanup through generic repositories, not a new business endpoint.
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IImportRecordCommandRepository records = scope.ServiceProvider.GetRequiredService<IImportRecordCommandRepository>();
            ISyncCheckpointCommandRepository checkpoints = scope.ServiceProvider.GetRequiredService<ISyncCheckpointCommandRepository>();
            IImportBatchCommandRepository batches = scope.ServiceProvider.GetRequiredService<IImportBatchCommandRepository>();
            records.Delete(Assert.IsType<ImportRecord>(await records.GetByIdAsync(record, ct)));
            checkpoints.Delete(Assert.IsType<SyncCheckpoint>(await checkpoints.GetByIdAsync(checkpoint, ct)));
            batches.Delete(Assert.IsType<ImportBatch>(await batches.GetHeaderAsync(batch, ct)));
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
        }
        Assert.Equal(0, await verify.QuerySingleAsync<int>("SELECT COUNT(*) FROM dataimport.ImportBatches WHERE Id=@batch;", new { batch }));
        Assert.Equal(0, await verify.QuerySingleAsync<int>("SELECT COUNT(*) FROM dataimport.ImportRecords WHERE Id=@record;", new { record }));
        Assert.Equal(0, await verify.QuerySingleAsync<int>("SELECT COUNT(*) FROM dataimport.SyncCheckpoints WHERE Id=@checkpoint;", new { checkpoint }));
    }

    [Fact]
    public async Task Migration_preserves_legacy_rows_guards_nonempty_rollback_and_reinstalls()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using DataImportSqlFixture fixture = await DataImportSqlFixture.CreateAsync(ct);
        await using ServiceProvider provider = fixture.CreateProvider();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        DataImportDbContext context = scope.ServiceProvider.GetRequiredService<DataImportDbContext>();
        IMigrator migrator = context.GetService<IMigrator>();
        const string previous = "20261111061913_Create Database";
        await migrator.MigrateAsync(previous, ct);
        await using var sql = new SqlConnection(fixture.TargetConnection);
        await sql.OpenAsync(ct);
        var id = Guid.NewGuid();
        await sql.ExecuteAsync("""
            INSERT dataimport.ImportBatches (Id,SourceCode,EntityType,SourceBatchId,Status,TotalRecords,SucceededRecords,FailedRecords,SkippedRecords,StartedAt,CreatedAt)
            VALUES (@id,N'legacy',N'Brands',N'pub',0,0,0,0,0,SYSUTCDATETIME(),SYSUTCDATETIME());
            """, new { id });
        // Execute the reviewed deployment artifact twice against the actual old schema.
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx"))) { root = root.Parent; }
        Assert.NotNull(root);
        string artifact = Path.Combine(root.FullName, "scripts", "migrations", "DataImport", "20261231234349_UnifyDataImportInfrastructure_idempotent.sql");
        string script = await File.ReadAllTextAsync(artifact, ct);
        string[] statements = Regex.Split(script, @"(?im)^\s*GO\s*$");
        for (int run = 0; run < 2; run++)
        {
            foreach (string statement in statements.Where(statement => !string.IsNullOrWhiteSpace(statement)))
            {
                await sql.ExecuteAsync(new CommandDefinition(statement, cancellationToken: ct));
            }
        }
        Assert.Equal(1, await sql.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dataimport.__EFMigrationsHistory WHERE MigrationId=N'20261231234349_UnifyDataImportInfrastructure';"));
        await migrator.MigrateAsync(null, ct);
        Assert.False(context.Database.HasPendingModelChanges());
        Assert.Equal(3, await sql.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sys.tables WHERE schema_id=SCHEMA_ID('dataimport') AND name IN ('InboxMessages','OutboxMessages','IdempotencyRecords');"));
        Assert.Equal(1, await sql.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dataimport.ImportBatches WHERE Id=@id AND SourceCode=N'legacy';", new { id }));
        var receipt = Guid.NewGuid();
        await sql.ExecuteAsync("""
            INSERT dataimport.IdempotencyRecords (Id,OperationName,ScopeKey,IdempotencyKey,Fingerprint,ResultVersion)
            VALUES (@receipt,N'fixture',N'fixture',N'key',N'fingerprint',1);
            """, new { receipt });
        SqlException denied = await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync(previous, ct));
        Assert.Equal(51000, denied.Number);
        Assert.Equal(1, await sql.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dataimport.IdempotencyRecords WHERE Id=@receipt;", new { receipt }));
        await sql.ExecuteAsync("DELETE dataimport.IdempotencyRecords WHERE Id=@receipt;", new { receipt });
        await migrator.MigrateAsync(previous, ct);
        Assert.Equal(0, await sql.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sys.tables WHERE schema_id=SCHEMA_ID('dataimport') AND name IN ('InboxMessages','OutboxMessages','IdempotencyRecords');"));
        Assert.Equal(1, await sql.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dataimport.ImportBatches WHERE Id=@id;", new { id }));
        await migrator.MigrateAsync(null, ct);
        Assert.False(context.Database.HasPendingModelChanges());
    }

    private static async Task<T> SendAsync<T>(ServiceProvider provider, IRequest<T> request, CancellationToken ct)
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, ct);
    }
}
