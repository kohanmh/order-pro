using System.Collections;
using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.DataImport.Domain.ImportBatches;
using OrderPro.Modules.DataImport.Domain.ImportRecords;
using OrderPro.Modules.DataImport.Domain.SyncCheckpoints;
using OrderPro.Modules.DataImport.Infrastructure.Apply;
using OrderPro.Modules.DataImport.Infrastructure.Apply.Brands;
using OrderPro.Modules.DataImport.Infrastructure.Apply.Categories;
using OrderPro.Modules.DataImport.Infrastructure.Apply.Customers;
using OrderPro.Modules.DataImport.Infrastructure.Apply.ProductCategories;
using OrderPro.Modules.DataImport.Infrastructure.Apply.Products;
using OrderPro.Modules.DataImport.Infrastructure.Apply.Stores;
using OrderPro.Modules.DataImport.Infrastructure.Apply.StoreVendorBranches;

namespace OrderPro.Modules.DataImport.UnitTests;

public sealed class DataImportBehaviorTests
{
    private static readonly DateTime Now = new(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Batch_and_record_lifecycle_keep_native_identity_and_retry_counter()
    {
        ImportBatch batch = ImportBatch.Create(" ETL ", " Brands ", " publication ", Now).Value;
        Assert.Equal("ETL", batch.SourceCode);
        Assert.Equal("publication", batch.SourceBatchId);
        Assert.True(batch.MarkProcessing().IsSuccess);
        ImportRecord record = batch.AddRecord(" external ", " version ", "{}", Now).Value;
        Assert.Equal(batch.Id, record.BatchId);
        Assert.Equal("external", record.ExternalId);
        Assert.Equal("version", record.SourceVersion);
        Assert.True(record.MarkProcessing().IsSuccess);
        Assert.Equal(1, record.Attempts);
        Assert.True(record.MarkProcessing().IsSuccess);
        Assert.Equal(1, record.Attempts);
        Assert.True(record.MarkFailed(new string('e', 2100), Now.AddMinutes(1), Now).IsSuccess);
        Assert.Equal(ImportRecord.MaxLastErrorLength, record.LastError!.Length);
        Assert.True(record.MarkProcessing().IsSuccess);
        Assert.Equal(2, record.Attempts);
        Assert.True(record.MarkSucceeded(Now).IsSuccess);
        Assert.Null(record.NextRetryAt);
        Assert.Null(record.LastError);
        Assert.True(batch.RecordSucceeded().IsSuccess);
        Assert.True(batch.Complete(Now).IsSuccess);
        Assert.Equal(ImportBatchStatus.Completed, batch.Status);
        Assert.True(batch.AddRecord("other", null, "{}", Now).IsFailure);
        Assert.True(record.MarkProcessing().IsFailure);
    }

    [Fact]
    public void Checkpoint_preserves_cursor_and_rejects_reclaim_after_completion()
    {
        SyncCheckpoint checkpoint = SyncCheckpoint.Create("ETL", "Brands", "pub", 2, null, Now).Value;
        Assert.True(checkpoint.MarkProcessing(Now).IsSuccess);
        Assert.True(checkpoint.AdvancePage("second", 1, 2, Now).IsSuccess);
        Assert.True(checkpoint.Fail(Now).IsSuccess);
        Assert.True(checkpoint.MarkProcessing(Now).IsSuccess);
        Assert.Equal("second", checkpoint.LastProcessedId);
        Assert.Equal(2L, checkpoint.ExtractedRecords);
        Assert.True(checkpoint.AdvancePage("third", 2, 3, Now).IsSuccess);
        Assert.True(checkpoint.Complete(Now).IsSuccess);
        Assert.True(checkpoint.MarkProcessing(Now).IsFailure);
        Assert.Equal(3L, checkpoint.ExtractedRecords);
    }

    [Theory]
    [InlineData("Brands", "ImportBrandsAsync")]
    [InlineData("Categories", "ImportCategoriesAsync")]
    [InlineData("Products", "ImportProductsAsync")]
    [InlineData("ProductCategories", "ImportProductCategoriesAsync")]
    [InlineData("Customers", "ImportCustomersAsync")]
    [InlineData("Stores", "ImportStoresAsync")]
    [InlineData("StoreVendorBranches", "ImportStoreVendorBranchesAsync")]
    public async Task Existing_applicators_keep_exact_downstream_key_and_replay_same_payload(string entity, string expectedMethod)
    {
        ICatalogImportApi catalog = DispatchProxy.Create<ICatalogImportApi, CaptureProxy>();
        ICustomersImportApi customers = DispatchProxy.Create<ICustomersImportApi, CaptureProxy>();
        IImportEntityApplicator applicator = entity switch
        {
            "Brands" => new BrandsImportApplicator(catalog, NullLogger<BrandsImportApplicator>.Instance),
            "Categories" => new CategoriesImportApplicator(catalog, NullLogger<CategoriesImportApplicator>.Instance),
            "Products" => new ProductsImportApplicator(catalog, NullLogger<ProductsImportApplicator>.Instance),
            "ProductCategories" => new ProductCategoriesImportApplicator(catalog, NullLogger<ProductCategoriesImportApplicator>.Instance),
            "Customers" => new CustomersImportApplicator(customers, NullLogger<CustomersImportApplicator>.Instance),
            "Stores" => new StoresImportApplicator(customers, NullLogger<StoresImportApplicator>.Instance),
            "StoreVendorBranches" => new StoreVendorBranchesImportApplicator(customers, NullLogger<StoreVendorBranchesImportApplicator>.Instance),
            _ => throw new InvalidOperationException()
        };
        var id = Guid.NewGuid();
        var reference = Guid.NewGuid();
        ImportBatch batch = ImportBatch.Create("etl", entity, "pub", Now).Value;
        string payload = JsonSerializer.Serialize(new
        {
            Id = id, Name = "Fixture", Slug = "fixture", Code = "fixture", Sku = "fixture",
            ProductId = reference, CategoryId = reference, CustomerId = reference, StoreId = reference,
            VendorId = reference, VendorBranchId = reference, BrandId = (Guid?)null, CityId = 1,
            IsActive = true, Unit = "piece", MinOrderQuantity = 1, MaxOrderQuantity = 10,
            PackSize = 1, PiecesPerCarton = 1, BasePrice = 10m, DMLTypeID = 1
        }, JsonSerializerOptions.Web);
        ImportRecord record = batch.AddRecord(id.ToString(), "version", payload, Now).Value;
        CaptureProxy proxy = entity is "Customers" or "Stores" or "StoreVendorBranches" ? (CaptureProxy)(object)customers : (CaptureProxy)(object)catalog;
        for (int i = 0; i < 2; i++)
        {
            IReadOnlyDictionary<long, ApplyOutcome> outcomes = await applicator.ApplyManyAsync([record], TestContext.Current.CancellationToken);
            Assert.True(outcomes[record.Id].Succeeded, outcomes[record.Id].Error);
            Assert.Equal(expectedMethod, proxy.Method);
            Assert.Equal($"di:{batch.Id:N}:{id:N}:1", proxy.Key);
        }
        Assert.Equal(2, proxy.Calls);
    }

    // DispatchProxy emits a derived type at runtime.
    #pragma warning disable CA1852
    internal class CaptureProxy : DispatchProxy
    {
        public string? Method { get; private set; }
        public string? Key { get; private set; }
        public int Calls { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Calls++;
            Method = targetMethod!.Name;
            object request = args![0]!;
            object item = Assert.Single(((IEnumerable)request.GetType().GetProperty("Items")!.GetValue(request)!).Cast<object>());
            Key = (string)item.GetType().GetProperty("IdempotencyKey")!.GetValue(item)!;
            var id = (Guid)item.GetType().GetProperty("Id")!.GetValue(item)!;
            Type responseType = targetMethod.ReturnType.GetGenericArguments()[0];
            Type resultType = responseType.GetProperty("Results")!.PropertyType.GetGenericArguments()[0];
            var results = Array.CreateInstance(resultType, 1);
            results.SetValue(Activator.CreateInstance(resultType, id, true, null), 0);
            object response = Activator.CreateInstance(responseType, [results])!;
            return typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(responseType).Invoke(null, [response]);
        }
    }
    #pragma warning restore CA1852
}
