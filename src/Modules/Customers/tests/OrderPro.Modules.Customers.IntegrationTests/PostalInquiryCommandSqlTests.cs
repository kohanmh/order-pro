using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerMembership;
using OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Create;
using OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Create;
using OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Create;
using OrderPro.Modules.Customers.Application.Stores.Commands.InquireMyStorePostalCode;
using OrderPro.Modules.Customers.Application.Stores.Commands.PostalInquiry;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Infrastructure;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Postal_inquiry_checks_membership_and_resolves_SQL_geography_before_recording_verification()
    {
        var postal = new CommandPostalProvider();
        var cache = new StoreRegistrationSqlTests.TestMyStorePostalInquiryStore();
        return WithDatabaseAsync(async (provider, ct) =>
        {
            (Guid customer, Guid store, _) = await SeedCustomerAndStoresAsync(provider, ct);
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
                await db.Database.ExecuteSqlRawAsync("""
                    CREATE USER [OrderProTestRead] WITHOUT LOGIN;
                    GRANT SELECT ON SCHEMA::[customers] TO [OrderProTestRead];
                    """, ct);
            }

            var member = Guid.NewGuid();
            var request = new InquireMyStorePostalCodeCommand(member, customer, "۱۲۳۴۵۶۷۸۹۰");
            Assert.Equal("Stores.InvalidPostalCode", (await SendCommandAsync(provider, request with { PostalCode = "123" }, ct)).Error.Code);
            Assert.Equal(StoreErrors.CustomerNotFound, (await SendCommandAsync(provider, request, ct)).Error);
            Assert.Equal(0, postal.Calls);
            Assert.True((await SendCommandAsync(provider, new GrantCustomerMembershipCommand(member, customer), ct)).IsSuccess);

            int country = (await SendCommandAsync(provider, new CreateCountryCommand("Iran", "IRN"), ct)).Value;
            int province = (await SendCommandAsync(provider, new CreateProvinceCommand(country, "Tehran", "THR"), ct)).Value;
            int city = (await SendCommandAsync(provider, new CreateCityCommand(province, "Tehran City"), ct)).Value;
            Assert.Equal(CommandPostalProvider.Unavailable, (await SendCommandAsync(provider, request, ct)).Error);

            postal.Healthy = true;
            InquireMyStorePostalCodeResponse response = (await SendCommandAsync(provider, request, ct)).Value;
            Assert.Equal(city, response.CityId);
            Assert.Equal("1234567890", response.PostalCode);
            Assert.Equal("Test address", response.Address);
            MyStorePostalInquiryRecord record = Assert.IsType<MyStorePostalInquiryRecord>(await cache.GetAsync(response.VerificationId, ct));
            Assert.Equal((member, customer), (record.UserId, record.CustomerId));
            Assert.Equal((35.5m, 51.5m), (record.Latitude, record.Longitude));

            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(member, (await db.Set<CustomerMembership>().SingleAsync(ct)).UserId);
                Assert.Equal(store, (await db.Set<Store>().SingleAsync(ct)).Id);
            });
        }, services => services
            .AddSingleton<IIdentityApi>(postal)
            .AddSingleton<IMyStorePostalInquiryStore>(cache)
            .AddKeyedScoped<IDbConnectionFactory>(typeof(CustomersQueryModule), (services, _) =>
                new CustomerQueryPersistenceSqlTests.TestReadConnectionFactory(
                    services.GetRequiredService<CustomersDbContext>().Database.GetConnectionString()!)));
    }

    private sealed class CommandPostalProvider : IIdentityApi
    {
        public static readonly Error Unavailable = Error.Problem("Test.PostalUnavailable", "Postal provider unavailable.");
        public bool Healthy { get; set; }
        public int Calls { get; private set; }

        public Task<Result<IdentityPostalCodeInquiryResult>> InquirePostalCodeAsync(
            string postalCode, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(Healthy
                ? Result.Success(new IdentityPostalCodeInquiryResult(postalCode, "Tehran", null, "Tehran City",
                    "شهر", null, null, null, null, " Test address ", "35.5", "51.5", null))
                : Result.Failure<IdentityPostalCodeInquiryResult>(Unavailable));
        }

        public Task<Result<IdentityProductCategoryGrant>> GetUserProductCategoryGrantAsync(Guid userId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
