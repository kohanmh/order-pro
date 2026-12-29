using System.Data.SqlTypes;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomers;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetAll;
using OrderPro.Modules.Customers.Application.Stores.Queries.SearchStores;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Cursor_searches_keep_datetime2_ticks_and_ties_across_consecutive_pages() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            var user = Guid.NewGuid();
            DateTime middle = new DateTime(2026, 6, 22, 8, 0, 0, DateTimeKind.Utc).AddTicks(10_001);
            DateTime[] timestamps = [middle.AddTicks(20_000), middle, middle, middle.AddTicks(-1)];
            var customers = new List<(Guid Id, DateTime CreatedAt)>();
            var stores = new List<(Guid Id, DateTime CreatedAt)>();
            var categories = new List<(Guid Id, DateTime CreatedAt)>();

            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
                ICustomersUnitOfWork unit = scope.ServiceProvider.GetRequiredService<ICustomersUnitOfWork>();
                for (int index = 0; index < timestamps.Length; index++)
                {
                    DateTime timestamp = timestamps[index];
                    Customer customer = Customer.Create("Cursor Customer", $"C{index}", "", "", "", "", "", "", "", "",
                        0m, "", "", null, timestamp).Value;
                    Store store = Store.Create(customer.Id, "Cursor Store", $"S{index}", timestamp).Value;
                    var category = StoreCategory.Create($"Cursor Category {index}", 0m, false);
                    db.AddRange(customer, store, CustomerMembership.Create(user, customer.Id), category);
                    db.Entry(category).Property(entity => entity.CreatedAt).CurrentValue = timestamp;
                    customers.Add((customer.Id, timestamp));
                    stores.Add((store.Id, timestamp));
                    categories.Add((category.Id, timestamp));
                }

                DateTime interleaved = middle.AddTicks(1);
                Customer foreign = Customer.Create("Cursor Customer", "CF", "", "", "", "", "", "", "", "",
                    0m, "", "", null, interleaved).Value;
                db.AddRange(foreign, Store.Create(foreign.Id, "Cursor Store", "SF", interleaved).Value);
                await unit.SaveChangesAsync(ct);
            }

            string[] before = await SnapshotCustomersAsync(provider, ct);
            await AssertCursorPagesAsync(customers, async token =>
            {
                SearchCustomersResponse page = (await SendCommandAsync(provider,
                    new SearchCustomersQuery("Cursor", false, 1, token, user), ct)).Value;
                var cursor = CustomerSearchCursor.Decode(page.NextCursor);
                return (Assert.Single(page.Items).Id, page.NextCursor, page.HasNextPage, cursor?.Id, cursor?.CreatedAt);
            });
            await AssertCursorPagesAsync(stores, async token =>
            {
                SearchStoresResponse page = (await SendCommandAsync(provider,
                    new SearchStoresQuery("Cursor", false, 1, token, user, null), ct)).Value;
                var cursor = StoreSearchCursor.Decode(page.NextCursor);
                return (Assert.Single(page.Items).Id, page.NextCursor, page.HasNextPage, cursor?.Id, cursor?.CreatedAt);
            });
            await AssertCursorPagesAsync(categories, async token =>
            {
                StoreCategorySearchResponse page = (await SendCommandAsync(provider,
                    new GetAllStoreCategoriesQuery("Cursor", false, 1, token), ct)).Value;
                var cursor = StoreCategorySearchCursor.Decode(page.NextCursor);
                return (Assert.Single(page.Items).Id, page.NextCursor, page.HasNextPage, cursor?.Id, cursor?.CreatedAt);
            });
            Assert.Equal(before, await SnapshotCustomersAsync(provider, ct));
        }, useDedicatedReadLogin: true);

    private static async Task AssertCursorPagesAsync(
        List<(Guid Id, DateTime CreatedAt)> rows,
        Func<string?, Task<(Guid Id, string? Cursor, bool HasNext, Guid? CursorId, DateTime? CursorTime)>> loadPage)
    {
        (Guid Id, DateTime CreatedAt)[] expected = [.. rows.OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => new SqlGuid(row.Id))];
        string? token = null;
        for (int index = 0; index < expected.Length; index++)
        {
            (Guid id, string? next, bool hasNext, Guid? cursorId, DateTime? cursorTime) = await loadPage(token);
            Assert.Equal(expected[index].Id, id);
            Assert.Equal(index + 1 < expected.Length, hasNext);
            if (hasNext)
            {
                Assert.NotNull(next);
                Assert.Equal(expected[index].Id, cursorId);
                Assert.Equal(expected[index].CreatedAt, cursorTime);
            }
            else
            {
                Assert.Null(next);
            }

            token = next;
        }
    }
}
