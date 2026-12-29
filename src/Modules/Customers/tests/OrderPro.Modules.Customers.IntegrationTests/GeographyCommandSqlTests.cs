using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Create;
using OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Delete;
using OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Update;
using OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Create;
using OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Delete;
using OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Update;
using OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Create;
using OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Delete;
using OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Update;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Geography_create_and_update_reject_missing_parents_without_changing_existing_rows() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            int country = (await SendCommandAsync(provider, new CreateCountryCommand("Country", "AAA"), ct)).Value;
            int province = (await SendCommandAsync(provider, new CreateProvinceCommand(country, "Province", "P1"), ct)).Value;
            int city = (await SendCommandAsync(provider, new CreateCityCommand(province, "City"), ct)).Value;
            const int MissingParent = int.MaxValue;

            Assert.Equal(CountryErrors.NotFound(MissingParent),
                (await SendCommandAsync(provider, new CreateProvinceCommand(MissingParent, "Invalid province", "P2"), ct)).Error);
            Assert.Equal(CountryErrors.NotFound(MissingParent),
                (await SendCommandAsync(provider, new UpdateProvinceCommand(province, MissingParent, "Moved province", "P2"), ct)).Error);
            Assert.Equal(ProvinceErrors.NotFound(MissingParent),
                (await SendCommandAsync(provider, new CreateCityCommand(MissingParent, "Invalid city"), ct)).Error);
            Assert.Equal(ProvinceErrors.NotFound(MissingParent),
                (await SendCommandAsync(provider, new UpdateCityCommand(city, MissingParent, "Moved city"), ct)).Error);

            await VerifyCommandStateAsync(provider, async db =>
            {
                Province savedProvince = await db.Set<Province>().SingleAsync(ct);
                Assert.Equal((province, country, "Province", "P1"), (savedProvince.Id, savedProvince.CountryId, savedProvince.Name, savedProvince.Code));
                City savedCity = await db.Set<City>().SingleAsync(ct);
                Assert.Equal((city, province, "City"), (savedCity.Id, savedCity.ProvinceId, savedCity.Name));
            });
        });

    [Fact]
    public Task Geography_commands_commit_each_level_and_reject_duplicates_and_deleting_parents() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            Assert.IsType<ValidationError>((await SendCommandAsync(provider, new CreateCountryCommand("", ""), ct)).Error);

            int country = (await SendCommandAsync(provider, new CreateCountryCommand("First country", "ONE"), ct)).Value;
            int otherCountry = (await SendCommandAsync(provider, new CreateCountryCommand("Second country", "TWO"), ct)).Value;
            int province = (await SendCommandAsync(provider, new CreateProvinceCommand(country, "First province", "P1"), ct)).Value;
            int otherProvince = (await SendCommandAsync(provider, new CreateProvinceCommand(otherCountry, "Second province", "P1"), ct)).Value;
            int city = (await SendCommandAsync(provider, new CreateCityCommand(province, "First city"), ct)).Value;
            int otherCity = (await SendCommandAsync(provider, new CreateCityCommand(otherProvince, "Second city"), ct)).Value;

            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal("First country", (await db.Set<Country>().SingleAsync(row => row.Id == country, ct)).Name);
                Assert.Equal(country, (await db.Set<Province>().SingleAsync(row => row.Id == province, ct)).CountryId);
                Assert.Equal(province, (await db.Set<City>().SingleAsync(row => row.Id == city, ct)).ProvinceId);
            });

            Assert.Equal(CountryErrors.NameAlreadyExists("First country"),
                (await SendCommandAsync(provider, new CreateCountryCommand("First country", "OTH"), ct)).Error);
            Assert.Equal(CountryErrors.CodeAlreadyExists("ONE"),
                (await SendCommandAsync(provider, new CreateCountryCommand("Another country", "ONE"), ct)).Error);
            Assert.Equal(ProvinceErrors.NameAlreadyExists("First province"),
                (await SendCommandAsync(provider, new CreateProvinceCommand(country, "First province", "P2"), ct)).Error);
            Assert.Equal(ProvinceErrors.CodeAlreadyExists("P1"),
                (await SendCommandAsync(provider, new CreateProvinceCommand(country, "Another province", "P1"), ct)).Error);
            Assert.Equal(CityErrors.NameAlreadyExists("First city"),
                (await SendCommandAsync(provider, new CreateCityCommand(province, "First city"), ct)).Error);
            Assert.Equal(CountryErrors.HasAssociatedProvinces(country),
                (await SendCommandAsync(provider, new DeleteCountryCommand(country), ct)).Error);
            Assert.Equal(ProvinceErrors.HasAssociatedCities(province),
                (await SendCommandAsync(provider, new DeleteProvinceCommand(province), ct)).Error);

            Assert.Equal(CountryErrors.CodeAlreadyExists("TWO"),
                (await SendCommandAsync(provider, new UpdateCountryCommand(country, "Renamed country", "TWO"), ct)).Error);
            Assert.Equal(ProvinceErrors.CodeAlreadyExists("P1"),
                (await SendCommandAsync(provider, new UpdateProvinceCommand(province, otherCountry, "Moved province", "P1"), ct)).Error);
            Assert.Equal(CityErrors.NameAlreadyExists("Second city"),
                (await SendCommandAsync(provider, new UpdateCityCommand(city, province, "Second city"), ct)).Error);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal("First country", (await db.Set<Country>().SingleAsync(row => row.Id == country, ct)).Name);
                Assert.Equal(country, (await db.Set<Province>().SingleAsync(row => row.Id == province, ct)).CountryId);
                Assert.Equal("First city", (await db.Set<City>().SingleAsync(row => row.Id == city, ct)).Name);
                Assert.Equal(2, await db.Set<Country>().CountAsync(ct));
                Assert.Equal(2, await db.Set<Province>().CountAsync(ct));
                Assert.Equal(2, await db.Set<City>().CountAsync(ct));
            });

            Assert.True((await SendCommandAsync(provider, new UpdateCountryCommand(country, "Renamed country", "ONE"), ct)).IsSuccess);
            Assert.True((await SendCommandAsync(provider, new UpdateProvinceCommand(province, country, "Renamed province", "P1"), ct)).IsSuccess);
            Assert.True((await SendCommandAsync(provider, new UpdateCityCommand(city, province, "Renamed city"), ct)).IsSuccess);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal("Renamed country", (await db.Set<Country>().SingleAsync(row => row.Id == country, ct)).Name);
                Assert.Equal("Renamed province", (await db.Set<Province>().SingleAsync(row => row.Id == province, ct)).Name);
                Assert.Equal("Renamed city", (await db.Set<City>().SingleAsync(row => row.Id == city, ct)).Name);
            });

            Assert.True((await SendCommandAsync(provider, new DeleteCityCommand(city), ct)).IsSuccess);
            Assert.True((await SendCommandAsync(provider, new DeleteProvinceCommand(province), ct)).IsSuccess);
            Assert.True((await SendCommandAsync(provider, new DeleteCountryCommand(country), ct)).IsSuccess);
            Assert.Equal(CountryErrors.NotFound(country),
                (await SendCommandAsync(provider, new UpdateCountryCommand(country, "Deleted country", "ONE"), ct)).Error);
            Assert.Equal(ProvinceErrors.NotFound(province),
                (await SendCommandAsync(provider, new UpdateProvinceCommand(province, otherCountry, "Deleted province", "P2"), ct)).Error);
            Assert.Equal(CityErrors.NotFound(city),
                (await SendCommandAsync(provider, new UpdateCityCommand(city, otherProvince, "Deleted city"), ct)).Error);
            Assert.Equal(CountryErrors.NotFound(country), (await SendCommandAsync(provider, new DeleteCountryCommand(country), ct)).Error);
            Assert.Equal(ProvinceErrors.NotFound(province), (await SendCommandAsync(provider, new DeleteProvinceCommand(province), ct)).Error);
            Assert.Equal(CityErrors.NotFound(city), (await SendCommandAsync(provider, new DeleteCityCommand(city), ct)).Error);

            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(otherCountry, (await db.Set<Country>().SingleAsync(ct)).Id);
                Assert.Equal(otherProvince, (await db.Set<Province>().SingleAsync(ct)).Id);
                Assert.Equal(otherCity, (await db.Set<City>().SingleAsync(ct)).Id);
            });
        });

    private static async Task<TResponse> SendCommandAsync<TResponse>(
        ServiceProvider provider, IRequest<TResponse> command, CancellationToken ct)
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(command, ct);
    }

    private static async Task VerifyCommandStateAsync(ServiceProvider provider, Func<CustomersDbContext, Task> verify)
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
        db.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
        await verify(db);
    }
}
