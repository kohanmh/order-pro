using System.Text.Json;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Brands;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Categories;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Customers;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.ProductCategories;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Products;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Stores;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.StoreVendorBranches;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.VendorPrices;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.VendorProducts;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Source;

namespace OrderPro.Modules.DataImport.IntegrationTests;

public sealed class DataImportExternalSourceSqlTests
{
    internal static readonly Dictionary<string, Type> RowTypes = new(StringComparer.Ordinal)
    {
        ["Brands"] = typeof(EtlBrand),
        ["Categories"] = typeof(EtlCategory),
        ["Customers"] = typeof(EtlCustomer),
        ["ProductCategories"] = typeof(EtlProductCategory),
        ["Products"] = typeof(EtlProduct),
        ["Stores"] = typeof(EtlStore),
        ["StoreVendorBranches"] = typeof(EtlStoreVendorBranch),
        ["VendorPrices"] = typeof(EtlVendorPrice),
        ["VendorProducts"] = typeof(EtlVendorProduct)
    };

    [Fact]
    public async Task All_nine_actual_source_readers_preserve_keyset_pages_payload_order_and_read_only_principal()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using DataImportSqlFixture fixture = await DataImportSqlFixture.CreateAsync(ct);
        await using ServiceProvider provider = fixture.CreateProvider();
        await using var source = new SqlConnection(fixture.SourceAdminConnection);
        await source.OpenAsync(ct);
        var publication = Guid.NewGuid();
        var other = Guid.NewGuid();
        foreach ((string table, Type rowType) in RowTypes)
        {
            await DataImportSqlFixture.CreateTableAsync(source, table, rowType);
            await DataImportSqlFixture.InsertPublicationAsync(source, table, publication);
            await DataImportSqlFixture.InsertPublicationAsync(source, table, other, status: 1);
            await DataImportSqlFixture.InsertRowAsync(source, table, rowType, Guid.NewGuid(), publication);
            await DataImportSqlFixture.InsertRowAsync(source, table, rowType, Guid.NewGuid(), publication);
            await DataImportSqlFixture.InsertRowAsync(source, table, rowType, Guid.NewGuid(), other);
        }
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IEtlTableReader[] readers = scope.ServiceProvider.GetServices<IEtlTableReader>().ToArray();
        Assert.Equal(9, readers.Length);
        EtlPublicationBatchReader batches = scope.ServiceProvider.GetRequiredService<EtlPublicationBatchReader>();
        foreach (IEtlTableReader reader in readers)
        {
            Assert.Equal(publication, Assert.Single(await batches.GetCompletedAsync(reader.EntityType, ct)).Guid);
            EtlExtractedRow first = Assert.Single(await reader.ReadPageAsync(publication, null, 1, ct));
            EtlExtractedRow second = Assert.Single(await reader.ReadPageAsync(publication, first.ExternalId, 1, ct));
            Assert.NotEqual(first.ExternalId, second.ExternalId);
            Assert.Empty(await reader.ReadPageAsync(publication, second.ExternalId, 1, ct));
            foreach (EtlExtractedRow row in new[] { first, second })
            {
                using var payload = JsonDocument.Parse(row.Payload);
                Assert.Equal(Guid.Parse(row.ExternalId), payload.RootElement.GetProperty("id").GetGuid());
                Assert.Equal(publication, payload.RootElement.GetProperty("publicationBatchesGUID").GetGuid());
                string expectedVersion = reader.EntityType is "ProductCategories" or "StoreVendorBranches" ? publication.ToString() : "AQID";
                Assert.Equal(expectedVersion, row.SourceVersion);
            }
        }
        await using var read = new SqlConnection(fixture.SourceReadConnection);
        await read.OpenAsync(ct);
        SqlException denied = await Assert.ThrowsAsync<SqlException>(() => read.ExecuteAsync("UPDATE dbo.Brands SET Name=N'not-permitted';"));
        Assert.Equal(229, denied.Number);
        IDapperQueryExecutor<DataImportSourceQueryModule> executor = scope.ServiceProvider.GetRequiredService<IDapperQueryExecutor<DataImportSourceQueryModule>>();
        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.QueryAsync<int>(QueryConsistency.Eventual, "dataimport.source.invalid-write",
            "DELETE FROM dbo.Brands;", null, ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.QueryAsync<int>(QueryConsistency.Eventual, "dataimport.source.invalid-schema",
            "SELECT Id FROM dataimport.ImportBatches;", null, ct));
    }
}
