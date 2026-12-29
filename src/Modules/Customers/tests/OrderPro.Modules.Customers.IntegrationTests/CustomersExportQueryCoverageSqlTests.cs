using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Application.Export.Queries.ExportCustomersMasterData;
using OrderPro.Modules.Customers.Application.Stores.Queries.SuggestStoreAddress;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Export_query_maps_all_supported_SQL_projections() =>
        WithQueryCoverageAsync(async (provider, seed, ct) =>
        {
            (string Resource, string Header, string Row)[] fixtures =
            [
                ("countries", "code,name,isActive", "IRN,Iran,True"),
                ("provinces", "code,name,countryCode,isActive", "THR,Tehran,IRN,True"),
                ("cities", "code,name,provinceCode,isActive", string.Create(CultureInfo.InvariantCulture, $"{seed.City},Tehran City,THR,True")),
                ("customer-categories", "slug,name,color,sortOrder,isActive", "retail,Retail,#112233,1,True"),
                ("store-categories", "name,discountPercent,isDefault,sortOrder", "Default category,"),
                ("customers", "code,name,phone,nationalCode,economicCode,creditLimit,isActive", "OWN,Kian Customer,"),
                ("stores", "code,name,customerCode,phone,isActive", "S1,کیان Market,OWN,"),
                ("store-vendor-branches", "storeCode,vendorId,vendorBranchId", $"S1,{seed.Vendor:D},{seed.Branch:D}")
            ];
            foreach ((string resource, string header, string row) in fixtures)
            {
                CustomersExportResponse export = (await SendCommandAsync(provider, new ExportCustomersMasterDataQuery(resource), ct)).Value;
                Assert.Equal((resource, "csv"), (export.Resource, export.Format));
                Assert.StartsWith(header + Environment.NewLine, export.Content, StringComparison.Ordinal);
                Assert.Contains(row, export.Content, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("Archived Store", export.Content, StringComparison.Ordinal);
            }
            Assert.Equal("Customers.Export.UnknownResource",
                (await SendCommandAsync(provider, new ExportCustomersMasterDataQuery("unrecognized"), ct)).Error.Code);
        });

    [Fact]
    public Task City_export_preserves_the_CSV_contract_for_empty_and_Persian_data() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            const string header = "code,name,provinceCode,isActive";
            var query = new ExportCustomersMasterDataQuery("  CiTiEs  ");
            CustomersExportResponse empty = (await SendCommandAsync(provider, query, ct)).Value;
            Assert.Equal(("cities", "csv", header + Environment.NewLine), (empty.Resource, empty.Format, empty.Content));

            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            ICustomersUnitOfWork unit = scope.ServiceProvider.GetRequiredService<ICustomersUnitOfWork>();
            var country = Country.Create("ایران", "IRN");
            db.Add(country);
            await unit.SaveChangesAsync(ct);
            var province = Province.Create(country.Id, "تهران", "THR");
            db.Add(province);
            await unit.SaveChangesAsync(ct);
            var city = City.Create(province.Id, "تهران, «شهر \"قدیم\"»");
            db.Add(city);
            await unit.SaveChangesAsync(ct);

            string[] before = await SnapshotCustomersAsync(provider, ct);
            CustomersExportResponse actual = (await SendCommandAsync(provider, query, ct)).Value;
            string row = string.Create(CultureInfo.InvariantCulture, $"""{city.Id},"تهران, «شهر ""قدیم""»",THR,True""");
            Assert.Equal(("cities", "csv", header + Environment.NewLine + row + Environment.NewLine),
                (actual.Resource, actual.Format, actual.Content));
            Assert.Equal(before, await SnapshotCustomersAsync(provider, ct));
        }, useDedicatedReadLogin: true);

    [Fact]
    public Task Address_suggestion_validates_coordinates_and_propagates_the_provider_result_through_MediatR()
    {
        var address = new QueryAddressLookup();
        return WithQueryCoverageAsync(async (provider, _, ct) =>
        {
            var query = new SuggestStoreAddressQuery(35.5m, 51.5m);
            Assert.Equal("Stores.InvalidCoordinates", (await SendCommandAsync(provider, query with { Latitude = 91m }, ct)).Error.Code);
            Assert.Empty(address.Calls);
            Assert.Equal("Fixture address", (await SendCommandAsync(provider, query, ct)).Value);
            Assert.Equal((35.5m, 51.5m), Assert.Single(address.Calls));
            using var cancelled = new CancellationTokenSource();
            await cancelled.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => SendCommandAsync(provider, query, cancelled.Token));
        }, services => services.AddSingleton<IStoreAddressLookup>(address));
    }

    private sealed class QueryAddressLookup : IStoreAddressLookup
    {
        public List<(decimal Latitude, decimal Longitude)> Calls { get; } = [];

        public Task<Result<string>> FindAsync(decimal latitude, decimal longitude, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls.Add((latitude, longitude));
            return Task.FromResult(Result.Success("Fixture address"));
        }
    }
}
