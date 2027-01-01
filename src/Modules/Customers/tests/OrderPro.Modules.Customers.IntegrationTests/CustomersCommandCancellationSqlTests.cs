using System.Reflection;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Create;
using OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Delete;
using OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Update;
using OrderPro.Modules.Customers.Application.Customers.Commands.AdjustCustomerCredit;
using OrderPro.Modules.Customers.Application.Customers.Commands.AssignCustomerCategory;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateRegisteredCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.DeleteCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.DeleteCustomerMembership;
using OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerAccess;
using OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerMembership;
using OrderPro.Modules.Customers.Application.Customers.Commands.GrantStoreAccess;
using OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;
using OrderPro.Modules.Customers.Application.Customers.Commands.RegisterUnverifiedCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.RemoveCustomerCategory;
using OrderPro.Modules.Customers.Application.Customers.Commands.RestoreCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.RevokeStoreAccess;
using OrderPro.Modules.Customers.Application.Customers.Commands.SetCustomerCreditLimit;
using OrderPro.Modules.Customers.Application.Customers.Commands.UpdateCustomer;
using OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Create;
using OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Delete;
using OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Update;
using OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Create;
using OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Delete;
using OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Update;
using OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Create;
using OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Delete;
using OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Update;
using OrderPro.Modules.Customers.Application.StoreCategories.Commands.Create;
using OrderPro.Modules.Customers.Application.StoreCategories.Commands.Delete;
using OrderPro.Modules.Customers.Application.StoreCategories.Commands.Update;
using OrderPro.Modules.Customers.Application.Stores.Commands.Activation;
using OrderPro.Modules.Customers.Application.Stores.Commands.AssignStoreCategories;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateMyStore;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateStore;
using OrderPro.Modules.Customers.Application.Stores.Commands.DeactivateMyStore;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStores;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStoreVendorBranches;
using OrderPro.Modules.Customers.Application.Stores.Commands.InquireMyStorePostalCode;
using OrderPro.Modules.Customers.Application.Stores.Commands.MapStoreVendorBranch;
using OrderPro.Modules.Customers.Application.Stores.Commands.RemoveStoreCategory;
using OrderPro.Modules.Customers.Application.Stores.Commands.RemoveStoreVendorBranch;
using OrderPro.Modules.Customers.Application.Stores.Commands.UpdateStore;
using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Commands.Create;
using OrderPro.Modules.Customers.Application.Integrations.Ordering;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;
using OrderPro.Modules.Customers.Application.Stores.Commands.PostalInquiry;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task All_customer_commands_honor_a_cancelled_request_without_persisting() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            Guid vendor = Assert.Single(await provider.GetRequiredService<IPricingQueryApi>().GetVendorsAsync(ct)).Id;
            IBaseCommand[] commands = CreateCancellationRequests(vendor);
            Type[] handlers = [.. System.Reflection.Assembly.Load("OrderPro.Modules.Customers.Application").GetTypes()
                .SelectMany(type => type.GetInterfaces())
                .Where(type => type.IsGenericType
                    && (type.GetGenericTypeDefinition() == typeof(ICommandHandler<>)
                        || type.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)))
                .Select(type => type.GetGenericArguments()[0]).Distinct().OrderBy(type => type.Name)];
            Assert.Equal(handlers, commands.Select(command => command.GetType()).OrderBy(type => type.Name));

            var cancelled = new CancellationToken(canceled: true);
            foreach (IBaseCommand command in commands)
            {
                ct.ThrowIfCancellationRequested();
                await using AsyncServiceScope scope = provider.CreateAsyncScope();
                ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
                Exception? error = await Record.ExceptionAsync(() => sender.Send((object)command, cancelled));
                Assert.True(error is OperationCanceledException,
                    $"{command.GetType().Name} returned instead of observing cancellation: {error?.GetType().Name ?? "no exception"}");
            }

            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.False(await db.Set<Country>().AnyAsync(ct));
                Assert.False(await db.Set<Province>().AnyAsync(ct));
                Assert.False(await db.Set<City>().AnyAsync(ct));
                Assert.False(await db.Set<Customer>().AnyAsync(ct));
                Assert.False(await db.Set<Store>().AnyAsync(ct));
                Assert.False(await db.Set<CustomerMembership>().AnyAsync(ct));
                Assert.False(await db.Set<CustomerCategory>().AnyAsync(ct));
                Assert.False(await db.Set<StoreCategory>().AnyAsync(ct));
                Assert.False(await db.Set<VendorBranchAccessRequest>().AnyAsync(ct));
                Assert.False(await db.Set<IdempotencyRecord>().AnyAsync(ct));
                Assert.False(await db.Set<OutboxMessage>().AnyAsync(ct));
            });
        }, services =>
        {
            IPricingQueryApi pricing = DispatchProxy.Create<IPricingQueryApi, StoreRegistrationSqlTests.PricingStub>();
            var fixture = (StoreRegistrationSqlTests.PricingStub)pricing;
            fixture.Vendors = [new(Guid.NewGuid(), "VENDOR", "Vendor", true)];
            fixture.OnVendorLookup = token => token.IsCancellationRequested ? Task.FromCanceled(token) : Task.CompletedTask;
            services.AddSingleton(pricing)
                .AddSingleton<IPricingCoverageApi>(pricing)
                .AddSingleton<IPricingVendorDirectoryApi>(pricing)
                .AddSingleton<IPricingAvailabilityApi>(pricing)
                .AddSingleton<IPricingOfferApi>(pricing)
                .AddSingleton<IPricingClient>(new CommandVendorBranches([]))
                .AddSingleton<IOrderingMethodsClient>(new CommandOrderingStub())
                .AddSingleton<IIdentityPostalInquiryApi>(new CommandPostalProvider())
                .AddSingleton<IMyStorePostalInquiryStore>(new StoreRegistrationSqlTests.TestMyStorePostalInquiryStore());
        });

    private static IBaseCommand[] CreateCancellationRequests(Guid vendor)
    {
        var customer = Guid.NewGuid();
        var store = Guid.NewGuid();
        var user = Guid.NewGuid();
        var category = Guid.NewGuid();
        var branch = Guid.NewGuid();
        const int Country = 1;
        const int Province = 2;
        const int City = 3;
        const string Key = "cancelled-fixture";
        const string Version = "AAAAAAAAAAE=";

        return
        [
            new AdjustCustomerCreditCommand(user, customer, 10m, "Fixture credit", Key),
            new AssignCustomerCategoryCommand(customer, [category]),
            new AssignStoreCategoriesCommand(store, [category]),
            new CreateCityCommand(Province, "City"),
            new CreateCountryCommand("Country", "AAA"),
            new CreateCustomerCommand(user, "CANCEL", "Customer", Key, "", ""),
            new CreateCustomerCategoryCommand("Category", "category", "", "#123456"),
            new CreateMyStoreCommand(user, customer, Guid.NewGuid(), "Store", "1234567890", null, null, null, Guid.NewGuid()),
            new CreateProvinceCommand(Country, "Province", "P1"),
            new CreateRegisteredCustomerCommand(user, "First", "Last", "09123456789", "0000006839"),
            new CreateStoreCategoryCommand("Category", 0m, false),
            new CreateStoreCommand(user, customer, "Store", "CANCEL", Key),
            new CreateVendorBranchAccessRequestCommand(user, customer, store, vendor),
            new DeactivateMyStoreCommand(user, customer, store),
            new DeleteCityCommand(City),
            new DeleteCountryCommand(Country),
            new DeleteCustomerCategoryCommand(category),
            new DeleteCustomerCommand(customer),
            new DeleteCustomerMembershipCommand(Guid.NewGuid()),
            new DeleteProvinceCommand(Province),
            new DeleteStoreCategoryCommand(category),
            new GrantCustomerAccessCommand(user, [new(customer, [store])]),
            new GrantCustomerMembershipCommand(user, customer),
            new GrantStoreAccessCommand(user, customer, store),
            new ImportCustomersCommand([new(customer, ImportCustomerActions.Upsert, Key, "CANCEL", "Customer")]),
            new ImportStoresCommand([new(store, ImportStoreActions.Upsert, Key, customer, "Store", "CANCEL")]),
            new ImportStoreVendorBranchesCommand([new(Guid.NewGuid(), ImportStoreVendorBranchActions.Upsert, Key, store, vendor, branch)]),
            new InquireMyStorePostalCodeCommand(user, customer, "1234567890"),
            new MapStoreVendorBranchCommand(store, vendor, branch, vendor, Key),
            new RegisterUnverifiedCustomerCommand(Guid.NewGuid(), user, "First", "Last"),
            new RemoveCustomerCategoryCommand(customer, category),
            new RemoveStoreCategoryCommand(store, category),
            new RemoveStoreVendorBranchCommand(store, Guid.NewGuid()),
            new RestoreCustomerCommand(customer),
            new RevokeStoreAccessCommand(Guid.NewGuid()),
            new SetCustomerCreditLimitCommand(customer, 10m, Version, Key),
            new StoreActivationCommand(store, false),
            new UpdateCityCommand(City, Province, "City"),
            new UpdateCountryCommand(Country, "Country", "AAA"),
            new UpdateCustomerCategoryCommand(category, "Category", "category", "", "#123456", 0, true, Version),
            new UpdateCustomerCommand(customer, "Customer", true, Version, Key, "", ""),
            new UpdateProvinceCommand(Province, Country, "Province", "P1"),
            new UpdateStoreCategoryCommand(category, "Category", 0m, false, 0),
            new UpdateStoreCommand(store, true, Version, Key, 0m)
        ];
    }
}
