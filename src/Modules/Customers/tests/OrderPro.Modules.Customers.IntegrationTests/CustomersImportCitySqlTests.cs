using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Create;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStores;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Store_import_validates_each_city_before_mutating_and_replays_without_duplicate_rows() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            QuerySeed seed = await SeedQueryCoverageAsync(provider, ct);
            int nextCity = (await SendCommandAsync(provider, new CreateCityCommand(seed.Province, "Next city"), ct)).Value;
            var valid = new ImportStoreItem(Guid.NewGuid(), ImportStoreActions.Upsert, "city-insert", seed.Customer,
                "Store with city", "CITY-S", CityId: seed.City);
            var optional = new ImportStoreItem(Guid.NewGuid(), ImportStoreActions.Upsert, "city-omitted", seed.Customer,
                "Store without city", "NULL-S");
            ImportStoreItem invalid = valid with { Id = Guid.NewGuid(), IdempotencyKey = "city-invalid", Code = "BAD-S", CityId = int.MaxValue };
            var batch = new ImportStoresCommand([valid, invalid, optional]);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                ImportStoresResult outcome = (await SendCommandAsync(provider, batch, ct)).Value;
                Assert.Collection(outcome.Results,
                    row => Assert.Equal(new ImportStoreItemResult(valid.Id, true), row),
                    row => Assert.Equal(new ImportStoreItemResult(invalid.Id, false, StoreErrors.CityNotFound.Code), row),
                    row => Assert.Equal(new ImportStoreItemResult(optional.Id, true), row));
            }
            await VerifyCityAsync(valid.Id, seed.City, "Store with city");
            await VerifyCityAsync(optional.Id, null, "Store without city");
            await VerifyCommandStateAsync(provider, async db =>
                Assert.False(await db.Set<Store>().AnyAsync(row => row.Id == invalid.Id || row.Code == invalid.Code, ct)));

            ImportStoreItem change = valid with { Action = ImportStoreActions.Update, IdempotencyKey = "city-change", CityId = nextCity };
            Assert.True(Assert.Single((await SendCommandAsync(provider, new ImportStoresCommand([change]), ct)).Value.Results).Succeeded);
            await VerifyCityAsync(valid.Id, nextCity, "Store with city");

            ImportStoreItem rejected = change with { IdempotencyKey = "city-rejected", CityId = 0, Name = "Rejected name" };
            Assert.Equal(StoreErrors.CityNotFound.Code,
                Assert.Single((await SendCommandAsync(provider, new ImportStoresCommand([rejected]), ct)).Value.Results).ErrorCode);
            await VerifyCityAsync(valid.Id, nextCity, "Store with city");

            ImportStoreItem clear = change with { CityId = null, IdempotencyKey = "city-clear" };
            Assert.True(Assert.Single((await SendCommandAsync(provider, new ImportStoresCommand([clear]), ct)).Value.Results).Succeeded);
            await VerifyCityAsync(valid.Id, null, "Store with city");

            Task VerifyCityAsync(Guid id, int? expected, string name) =>
                VerifyCommandStateAsync(provider, async db =>
                {
                    Store stored = await db.Set<Store>().AsNoTracking().SingleAsync(row => row.Id == id, ct);
                    Assert.Equal((seed.Customer, expected, name), (stored.CustomerId, stored.CityId, stored.Name));
                });
        }, useDedicatedReadLogin: true);
}
