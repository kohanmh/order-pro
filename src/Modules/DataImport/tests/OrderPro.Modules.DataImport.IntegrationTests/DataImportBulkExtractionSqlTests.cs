using System.Diagnostics;
using System.Text.Json;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.DataImport.Infrastructure.Extract;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Brands;

namespace OrderPro.Modules.DataImport.IntegrationTests;

public sealed class DataImportBulkExtractionSqlTests
{
    [Fact]
    public async Task Five_thousand_rows_are_staged_in_existing_page_boundaries_and_replay_does_not_duplicate()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using DataImportSqlFixture fixture = await DataImportSqlFixture.CreateAsync(ct);
        await using ServiceProvider provider = fixture.CreateProvider(extractBatchSize: 500, sourcePooling: true, targetPooling: true);
        await DataImportSqlFixture.MigrateDataImportAsync(provider, ct);
        await using var source = new SqlConnection(fixture.SourceAdminConnection);
        await source.OpenAsync(ct);
        await DataImportSqlFixture.CreateTableAsync(source, "Brands", typeof(EtlBrand));
        var publication = Guid.NewGuid();
        await DataImportSqlFixture.InsertPublicationAsync(source, "Brands", publication);
        await source.ExecuteAsync("""
            INSERT dbo.Brands (Id,PublicationBatchesGUID,Name,SearchName,Slug,LatinName,ImagePath,Priority,IsActive,IsFavourite,CreatedAtUtc,RowVersion,OutSourceID,DMLTypeID)
            SELECT TOP (5000) NEWID(),@publication,N'Fixture',N'Fixture',CONVERT(nvarchar(36),NEWID()),N'',N'',0,1,0,SYSUTCDATETIME(),0x0102,N'',1
            FROM sys.all_objects a CROSS JOIN sys.all_objects b;
            """, new { publication });
        double fresh;
        double replay;
        long freshAllocated;
        long replayAllocated;
        long allocated = GC.GetTotalAllocatedBytes(true);
        long started = Stopwatch.GetTimestamp();
        await RunAsync();
        fresh = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        freshAllocated = GC.GetTotalAllocatedBytes(true) - allocated;
        allocated = GC.GetTotalAllocatedBytes(true);
        started = Stopwatch.GetTimestamp();
        await RunAsync();
        replay = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        replayAllocated = GC.GetTotalAllocatedBytes(true) - allocated;

        await using var verify = new SqlConnection(fixture.TargetConnection);
        await verify.OpenAsync(ct);
        Assert.Equal(5000, await verify.QuerySingleAsync<int>("SELECT COUNT(*) FROM dataimport.ImportRecords;"));
        Assert.Equal(5000, await verify.QuerySingleAsync<int>("SELECT COUNT(DISTINCT ExternalId) FROM dataimport.ImportRecords;"));
        Assert.Equal(1, await verify.QuerySingleAsync<int>("SELECT COUNT(*) FROM dataimport.ImportBatches;"));
        Assert.Equal(5000, await verify.QuerySingleAsync<int>("SELECT TotalRecords FROM dataimport.ImportBatches;"));
        Assert.Equal(10, await verify.QuerySingleAsync<int>("SELECT LastProcessedPage FROM dataimport.SyncCheckpoints;"));
        Assert.Equal(5000L, await verify.QuerySingleAsync<long>("SELECT ExtractedRecords FROM dataimport.SyncCheckpoints;"));
        string? output = Environment.GetEnvironmentVariable("ORDERPRO_DATAIMPORT_PERF_RESULTS");
        if (!string.IsNullOrWhiteSpace(output))
        {
            await File.WriteAllTextAsync(output, JsonSerializer.Serialize(new { rows = 5000, pageSize = 500, freshMilliseconds = fresh,
                replayMilliseconds = replay, freshAllocatedBytes = freshAllocated, replayAllocatedBytes = replayAllocated }), ct);
        }

        async Task RunAsync()
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            await ActivatorUtilities.CreateInstance<ExtractEtlJob>(scope.ServiceProvider).Execute(DataImportPipelineSqlTests.JobContext(ct));
        }
    }
}
