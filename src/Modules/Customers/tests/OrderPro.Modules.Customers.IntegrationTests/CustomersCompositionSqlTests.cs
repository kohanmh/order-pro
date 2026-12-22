using OrderPro.Modules.Customers.Infrastructure.Database.Commands;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCategories;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreCategories;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Category_queries_distinguish_existing_empty_collections_from_missing_resources() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Customer customer = NewCustomer(Guid.NewGuid());
            Store store = Store.Create(customer.Id, "Store", "STORE", DateTime.UtcNow).Value;
            db.AddRange(customer, store);
            await new CustomersUnitOfWork(db).SaveChangesAsync(ct);

            ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
            Assert.Empty((await sender.Send(new GetCustomerCategoriesQuery(customer.Id), ct)).Value);
            Assert.Empty((await sender.Send(new GetStoreCategoriesQuery(store.Id), ct)).Value);
            Assert.Equal("Customers.NotFound", (await sender.Send(new GetCustomerCategoriesQuery(Guid.NewGuid()), ct)).Error.Code);
            Assert.Equal("Stores.NotFound", (await sender.Send(new GetStoreCategoriesQuery(Guid.NewGuid()), ct)).Error.Code);
        }, useReadDatabase: true);
}
