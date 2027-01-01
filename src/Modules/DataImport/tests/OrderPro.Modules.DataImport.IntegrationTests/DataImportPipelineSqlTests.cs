using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Catalog.Infrastructure.Database;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.DataImport.Application.Abstractions.Data;
using OrderPro.Modules.DataImport.Domain.ImportRecords;
using OrderPro.Modules.DataImport.Infrastructure.Apply;
using OrderPro.Modules.DataImport.Infrastructure.Extract;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.Modules.Pricing.Infrastructure.Database;
using Quartz;

namespace OrderPro.Modules.DataImport.IntegrationTests;

public sealed class DataImportPipelineSqlTests
{
    [Fact]
    public async Task Actual_extract_and_apply_jobs_deliver_each_supported_type_to_real_destination_with_recovery()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using DataImportSqlFixture fixture = await DataImportSqlFixture.CreateAsync(ct);
        await using ServiceProvider provider = fixture.CreateProvider(destinations: true);
        await DataImportSqlFixture.MigrateDataImportAsync(provider, ct);
        Guid vendorId;
        Guid vendorBranchId;
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IServiceProvider services = scope.ServiceProvider;
            await services.GetRequiredService<CatalogDbContext>().Database.MigrateAsync(ct);
            await services.GetRequiredService<CustomersDbContext>().Database.MigrateAsync(ct);
            PricingDbContext pricing = services.GetRequiredService<PricingDbContext>();
            await pricing.Database.MigrateAsync(ct);
            var vendor = Vendor.Create("DataImport fixture vendor", "DI-VENDOR", DateTime.UtcNow);
            VendorBranch branch = VendorBranch.Create(vendor.Id, "Fixture branch", "DI-BRANCH").Value;
            pricing.Add(vendor);
            pricing.Add(branch);
            await services.GetRequiredService<OrderPro.Modules.Pricing.Application.Abstractions.Data.IUnitOfWork>().SaveChangesAsync(ct);
            vendorId = vendor.Id;
            vendorBranchId = branch.Id;
        }
        await fixture.GrantTargetReaderAsync(ct);
        await using var source = new SqlConnection(fixture.SourceAdminConnection);
        await source.OpenAsync(ct);
        foreach ((string table, Type rowType) in DataImportExternalSourceSqlTests.RowTypes)
        {
            await DataImportSqlFixture.CreateTableAsync(source, table, rowType);
        }
        await using var verify = new SqlConnection(fixture.TargetConnection);
        await verify.OpenAsync(ct);

        var brand = Guid.NewGuid();
        var category = Guid.NewGuid();
        var product = Guid.NewGuid();
        var customer = Guid.NewGuid();
        var store = Guid.NewGuid();
        var brandPublication = Guid.NewGuid();
        await AddAsync("Brands", brand, brandPublication, new() { ["Name"] = "Fixture brand", ["Slug"] = "di-brand" });
        await AddAsync("Brands", Guid.NewGuid(), brandPublication, new() { ["Name"] = "Second brand", ["Slug"] = "di-brand-2" }, addPublication: false);
        await AddAsync("Categories", category, Guid.NewGuid(), new() { ["Name"] = "Fixture category", ["Slug"] = "di-category" });
        await AddAsync("Products", product, Guid.NewGuid(), new() { ["Name"] = "Fixture product", ["Slug"] = "di-product", ["Sku"] = "DI-SKU", ["Unit"] = "Piece", ["BasePrice"] = 100m, ["VendorID"] = vendorId, ["MaxOrderQuantity"] = 10 });
        await AddAsync("Customers", customer, Guid.NewGuid(), new() { ["Code"] = "DI-CUSTOMER", ["Name"] = "Fixture customer", ["IsDeleted"] = false });
        await AddAsync("Stores", store, Guid.NewGuid(), new() { ["CustomerId"] = customer, ["Code"] = "DI-STORE", ["Name"] = "Fixture store", ["CityId"] = null });
        var empty = Guid.NewGuid();
        await DataImportSqlFixture.InsertPublicationAsync(source, "Categories", empty);
        await RunExtractAsync();
        Assert.Equal(6, await verify.QuerySingleAsync<int>("SELECT COUNT(*) FROM dataimport.ImportRecords;"));
        Assert.Equal(2, await verify.QuerySingleAsync<int>("SELECT LastProcessedPage FROM dataimport.SyncCheckpoints WHERE PublicationBatchId=@pub;", new { pub = brandPublication.ToString() }));
        Assert.Equal(0, await verify.QuerySingleAsync<int>("SELECT TotalRecords FROM dataimport.ImportBatches WHERE SourceBatchId=@pub;", new { pub = empty.ToString() }));
        await RunExtractAsync(); // Native checkpoint replay must not restage records.
        Assert.Equal(6, await verify.QuerySingleAsync<int>("SELECT COUNT(*) FROM dataimport.ImportRecords;"));
        await RunApplyAsync();
        await AssertAllSucceededAsync(6);
        Assert.Equal(1, await verify.QuerySingleAsync<int>("SELECT COUNT(*) FROM catalog.Brands WHERE Slug=N'di-brand';"));
        Guid actualProduct = await verify.QuerySingleAsync<Guid>("SELECT Id FROM catalog.Products WHERE Sku=N'DI-SKU';");
        Guid actualCategory = await verify.QuerySingleAsync<Guid>("SELECT Id FROM catalog.Categories WHERE Slug=N'di-category';");
        Assert.Equal(1, await verify.QuerySingleAsync<int>("SELECT COUNT(*) FROM customers.Customers WHERE Id=@customer;", new { customer }));
        Guid actualStore = await verify.QuerySingleAsync<Guid>("SELECT Id FROM customers.Stores WHERE CustomerId=@customer AND Code=N'DI-STORE';", new { customer });

        // There is no new external-ID remapping business policy. Use the already-owned target IDs
        // for the existing relationship contracts, including the actual Pricing branch validation.
        await AddAsync("ProductCategories", Guid.NewGuid(), Guid.NewGuid(), new() { ["ProductId"] = actualProduct, ["CategoryId"] = actualCategory });
        var mapping = Guid.NewGuid();
        await AddAsync("StoreVendorBranches", mapping, Guid.NewGuid(), new() { ["StoreId"] = actualStore, ["VendorId"] = vendorId, ["VendorBranchId"] = vendorBranchId });
        await RunExtractAsync();
        await RunApplyAsync();
        // Existing Customers-to-Pricing lookup rejects unauthenticated callers, including the
        // headless Quartz job. Preserve and prove the current failure instead of bypassing it.
        Assert.Equal("Stores.VendorBranchMismatch", await verify.QuerySingleAsync<string>("SELECT LastError FROM dataimport.ImportRecords WHERE EntityType=N'StoreVendorBranches';"));
        Assert.Equal(0, await verify.QuerySingleAsync<int>("SELECT COUNT(*) FROM customers.StoreVendorBranches WHERE StoreId=@actualStore AND VendorBranchId=@vendorBranchId;", new { actualStore, vendorBranchId }));
        await Task.Delay(TimeSpan.FromMilliseconds(1300), ct);
        IHttpContextAccessor caller = provider.GetRequiredService<IHttpContextAccessor>();
        caller.HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity("isolated-fixture")) };
        try
        {
            await RunApplyAsync();
        }
        finally
        {
            caller.HttpContext = null;
        }
        Assert.Equal(2, await verify.QuerySingleAsync<int>("SELECT Attempts FROM dataimport.ImportRecords WHERE EntityType=N'StoreVendorBranches';"));
        await AssertAllSucceededAsync(8);
        Assert.Equal(1, await verify.QuerySingleAsync<int>("SELECT COUNT(*) FROM catalog.ProductCategories WHERE ProductId=@actualProduct AND CategoryId=@actualCategory;", new { actualProduct, actualCategory }));
        Assert.Equal(1, await verify.QuerySingleAsync<int>("SELECT COUNT(*) FROM customers.StoreVendorBranches WHERE StoreId=@actualStore AND VendorBranchId=@vendorBranchId;", new { actualStore, vendorBranchId }));

        // Crash after destination commit, before the DataImport completion save. Resume the
        // existing Processing claim and retry with exactly the same downstream key.
        await AddAsync("Brands", brand, Guid.NewGuid(), new() { ["Name"] = "Updated brand", ["Slug"] = "di-brand", ["DMLTypeID"] = 2 });
        await RunExtractAsync();
        long recoveredRecord;
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IServiceProvider services = scope.ServiceProvider;
            IImportRecordCommandRepository records = services.GetRequiredService<IImportRecordCommandRepository>();
            ImportRecord record = Assert.Single(await records.GetReadyToApplyAsync("Brands", 10, DateTime.UtcNow, ct));
            recoveredRecord = record.Id;
            Assert.True(record.MarkProcessing().IsSuccess);
            await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
            IImportEntityApplicator applicator = Assert.Single(services.GetServices<IImportEntityApplicator>(), candidate => candidate.EntityType == "Brands");
            Assert.True((await applicator.ApplyManyAsync([record], ct))[record.Id].Succeeded);
        }
        Assert.Equal("Updated brand", await verify.QuerySingleAsync<string>("SELECT Name FROM catalog.Brands WHERE Slug=N'di-brand';"));
        await RunApplyAsync();
        await AssertAllSucceededAsync(9);
        Assert.Equal(1, await verify.QuerySingleAsync<int>("SELECT Attempts FROM dataimport.ImportRecords WHERE Id=@recoveredRecord;", new { recoveredRecord }));
        Assert.Equal(1, await verify.QuerySingleAsync<int>("SELECT COUNT(*) FROM catalog.Brands WHERE Slug=N'di-brand';"));

        await AddAsync("Brands", brand, Guid.NewGuid(), new() { ["Name"] = "Updated brand", ["Slug"] = "di-brand", ["DMLTypeID"] = 3 });
        await RunExtractAsync();
        await RunApplyAsync();
        await AssertAllSucceededAsync(10);
        Assert.False(await verify.QuerySingleAsync<bool>("SELECT IsActive FROM catalog.Brands WHERE Slug=N'di-brand';"));
        await RunExtractAsync();
        await RunApplyAsync();
        await AssertAllSucceededAsync(10);

        async Task AddAsync(string table, Guid id, Guid publication, Dictionary<string, object?> data, bool addPublication = true)
        {
            if (addPublication) { await DataImportSqlFixture.InsertPublicationAsync(source, table, publication); }
            await DataImportSqlFixture.InsertRowAsync(source, table, DataImportExternalSourceSqlTests.RowTypes[table], id, publication, data);
        }
        async Task RunExtractAsync()
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            await ActivatorUtilities.CreateInstance<ExtractEtlJob>(scope.ServiceProvider).Execute(JobContext(ct));
        }
        async Task RunApplyAsync()
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            await ActivatorUtilities.CreateInstance<ApplyImportJob>(scope.ServiceProvider).Execute(JobContext(ct));
        }
        async Task AssertAllSucceededAsync(int count)
        {
            Assert.Equal(count, await verify.QuerySingleAsync<int>("SELECT COUNT(*) FROM dataimport.ImportRecords;"));
            string[] errors = (await verify.QueryAsync<string>("SELECT COALESCE(LastError,N'Pending record') FROM dataimport.ImportRecords WHERE Status<>@status;", new { status = (int)ImportRecordStatus.Succeeded })).ToArray();
            Assert.True(errors.Length == 0, string.Join("; ", errors));
        }
    }

    internal static IJobExecutionContext JobContext(CancellationToken ct)
    {
        IJobExecutionContext context = DispatchProxy.Create<IJobExecutionContext, JobContextProxy>();
        ((JobContextProxy)(object)context).Token = ct;
        return context;
    }

    // DispatchProxy emits a derived type at runtime.
    #pragma warning disable CA1852
    internal class JobContextProxy : DispatchProxy
    {
        public CancellationToken Token { get; set; }
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name == "get_CancellationToken" ? Token : throw new NotSupportedException(targetMethod?.Name);
    }
    #pragma warning restore CA1852
}
