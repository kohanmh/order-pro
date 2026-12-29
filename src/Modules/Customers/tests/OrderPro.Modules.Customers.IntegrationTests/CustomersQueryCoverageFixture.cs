using System.Data.Common;
using System.Text.Json;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Customers.Application.Customers.Commands.AdjustCustomerCredit;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreAccessGrants;
using OrderPro.Modules.Customers.Domain.Stores.StoreCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    private static Task WithQueryCoverageAsync(
        Func<ServiceProvider, QuerySeed, CancellationToken, Task> test,
        Action<IServiceCollection>? configure = null) =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            QuerySeed seed = await SeedQueryCoverageAsync(provider, ct);
            string[] before = await SnapshotCustomersAsync(provider, ct);
            await test(provider, seed, ct);
            Assert.Equal(before, await SnapshotCustomersAsync(provider, ct));
        }, configure, useDedicatedReadLogin: true);

    private static async Task<QuerySeed> SeedQueryCoverageAsync(ServiceProvider provider, CancellationToken ct)
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        CustomersDbContext db = services.GetRequiredService<CustomersDbContext>();
        ICustomersUnitOfWork unit = services.GetRequiredService<ICustomersUnitOfWork>();
        DateTime now = new DateTime(2026, 6, 22, 8, 0, 0, DateTimeKind.Utc).AddTicks(10_001);
        var country = Country.Create("Iran", "IRN");
        db.Add(country);
        await unit.SaveChangesAsync(ct);
        var province = Province.Create(country.Id, "Tehran", "THR");
        db.Add(province);
        await unit.SaveChangesAsync(ct);
        var city = City.Create(province.Id, "Tehran City");
        db.Add(city);
        await unit.SaveChangesAsync(ct);

        Customer owner = Customer.Create("Kian Customer", "OWN", "Kian", "Member", "", "", "", "", "", "", 100m, "", "", null, now).Value;
        Customer other = Customer.Create("Other Customer", "OTHER", "", "", "", "", "", "", "", "", 0m, "", "", null, now).Value;
        Customer archived = NewCustomer(Guid.NewGuid());
        archived.Delete(null, "Fixture archive", now);
        Customer inactive = NewCustomer(Guid.NewGuid());
        inactive.SetActive(false, now);
        Store first = Store.Create(owner.Id, "کیان Market", "S1", now, tagCode: "TAG1", cityId: city.Id, latitude: 35.5m,
            longitude: 51.5m, discountPercent: 6m).Value;
        Store second = Store.Create(owner.Id, first.Name, "S2", now, latitude: 35.501m, longitude: 51.501m).Value;
        Store closed = Store.Create(owner.Id, "Closed Store", "CLOSED", now, isActive: false).Value;
        Store foreign = Store.Create(other.Id, "Foreign Store", "FOREIGN", now, latitude: 36.5m, longitude: 52.5m).Value;
        Store archivedStore = Store.Create(archived.Id, "Archived Store", "ARCHIVED", now, isActive: false).Value;
        var member = Guid.NewGuid();
        var restricted = Guid.NewGuid();
        var outsider = Guid.NewGuid();
        var customerCategory = CustomerCategory.Create("Retail", "retail", "Retail description", "#112233", 1, now);
        var inactiveCategory = CustomerCategory.Create("Inactive", "inactive", "", "#445566", 2, now);
        inactiveCategory.SetActive(false);
        var storeCategory = StoreCategory.Create("Default category", 4m, true);
        var otherStoreCategory = StoreCategory.Create("Second category", 2m, false);
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var pendingVendor = Guid.NewGuid();
        var payment = Guid.NewGuid();
        var delivery = Guid.NewGuid();
        StoreVendorBranch mapping = StoreVendorBranch.Create(first.Id, vendor, branch, vendor).Value;
        VendorBranchAccessRequest request = VendorBranchAccessRequest.Create(member, owner.Id, first.Id, pendingVendor, now).Value;
        db.AddRange(owner, other, archived, inactive, first, second, closed, foreign, archivedStore,
            CustomerMembership.Create(member, owner.Id), CustomerMembership.Create(restricted, owner.Id),
            CustomerMembership.Create(outsider, other.Id), CustomerMembership.Create(member, inactive.Id),
            StoreAccessGrant.Create(restricted, owner.Id, first.Id),
            customerCategory, inactiveCategory, storeCategory, otherStoreCategory,
            CustomerCategoryMembership.Create(owner.Id, customerCategory.Id),
            CustomerCategoryMembership.Create(owner.Id, inactiveCategory.Id),
            StoreCategoryMembership.Create(first.Id, storeCategory.Id),
            StoreMethodRestriction.Create(StoreMethodScope.Store, first.Id, StoreMethodKind.Payment, payment),
            StoreMethodRestriction.Create(StoreMethodScope.StoreCategory, storeCategory.Id, StoreMethodKind.Delivery, delivery),
            mapping, request);
        db.Entry(storeCategory).Property(category => category.CreatedAt).CurrentValue = now;
        db.Entry(otherStoreCategory).Property(category => category.CreatedAt).CurrentValue = now;
        await unit.SaveChangesAsync(ct);
        Assert.True((await SendCommandAsync(provider, new AdjustCustomerCreditCommand(member, owner.Id, 25m, "Fixture credit", "read-coverage-credit"), ct)).IsSuccess);

        return new QuerySeed(owner.Id, other.Id, archived.Id, inactive.Id, first.Id, second.Id, closed.Id, foreign.Id, archivedStore.Id,
            member, restricted, outsider, customerCategory.Id, inactiveCategory.Id, storeCategory.Id, otherStoreCategory.Id,
            country.Id, province.Id, city.Id, vendor, branch, pendingVendor, payment, delivery, mapping.Id, request.Id);
    }

    private static async Task<string[]> SnapshotCustomersAsync(ServiceProvider provider, CancellationToken ct)
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
        DbConnection connection = db.Database.GetDbConnection();
        await connection.OpenAsync(ct);
        IEnumerable<string> tables = await connection.QueryAsync<string>(new CommandDefinition("""
            SELECT t.name FROM sys.tables AS t
            JOIN sys.schemas AS s ON s.schema_id = t.schema_id
            WHERE s.name = N'customers' ORDER BY t.name;
            """, cancellationToken: ct));

        var snapshot = new List<string>();
        foreach (string table in tables)
        {
            // Generated test schemas use simple identifiers. The name comes from SQL metadata.
            Assert.Matches("^[A-Za-z0-9_]+$", table);
            IEnumerable<string> json = await connection.QueryAsync<string>(new CommandDefinition(
                $"SELECT * FROM [customers].[{table}] FOR JSON PATH, INCLUDE_NULL_VALUES;", cancellationToken: ct));
            snapshot.Add(table);
            string payload = string.Concat(json);
            using var document = JsonDocument.Parse(payload.Length == 0 ? "[]" : payload);
            snapshot.AddRange(document.RootElement.EnumerateArray().Select(row => row.GetRawText()).Order(StringComparer.Ordinal));
        }

        return [.. snapshot];
    }

    private sealed record QuerySeed(
        Guid Customer, Guid OtherCustomer, Guid ArchivedCustomer, Guid InactiveCustomer,
        Guid Store, Guid SecondStore, Guid ClosedStore, Guid ForeignStore, Guid ArchivedStore,
        Guid Member, Guid Restricted, Guid Outsider, Guid CustomerCategory, Guid InactiveCategory,
        Guid StoreCategory, Guid OtherStoreCategory, int Country, int Province, int City,
        Guid Vendor, Guid Branch, Guid PendingVendor, Guid Payment, Guid Delivery, Guid Mapping, Guid Request);
}
