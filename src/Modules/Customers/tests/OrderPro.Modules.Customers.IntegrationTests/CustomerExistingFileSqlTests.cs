using Microsoft.Data.SqlClient;
using OrderPro.Modules.Customers.Infrastructure.Database.Commands;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateRegisteredCustomer;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed class CustomerExistingFileSqlTests
{
    [Fact]
    public async Task Verified_user_joins_unassigned_file_and_cannot_replace_its_owner()
    {
        string? database = Environment.GetEnvironmentVariable("ORDERPRO_COVERAGE_QA_SQL");
        Assert.SkipWhen(string.IsNullOrEmpty(database), "Requires a migrated SQL Server test database.");
        CancellationToken ct = TestContext.Current.CancellationToken;
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:ReadDatabase"] = CustomersSqlFixture.ReadConnectionString(new SqlConnectionStringBuilder(database).InitialCatalog),
            ["ConnectionStrings:WriteDatabase"] = database
        };
        await using ServiceProvider services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(configuration)
            .AddSingleton<InsertOutboxMessagesInterceptor>()
            .AddSingleton<IDateTimeProvider, TestClock>()
            .AddApplication([System.Reflection.Assembly.Load("OrderPro.Modules.Customers.Application")])
            .AddCustomersModule(configuration)
            .BuildServiceProvider();
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
        CustomersDbContext context = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();

        const string nationalCode = "0000006839";
        string code = Guid.NewGuid().ToString("N");
        Customer file = Customer.Create("Imported file", code, "", "", nationalCode, "", "", "",
            "", "", 350, "", "", null, DateTime.UtcNow).Value;
        var user = Guid.NewGuid();
        context.Add(file);
        await new CustomersUnitOfWork(context).SaveChangesAsync(ct);
        try
        {
            var command = new CreateRegisteredCustomerCommand(user, "First", "Last", "09120000000", nationalCode);
            AssertSuccess(await sender.Send(command, ct));
            AssertSuccess(await sender.Send(command, ct));

            Result conflict = await sender.Send(command with { UserId = Guid.NewGuid() }, ct);
            Assert.Equal("Customers.RegistrationRequiresReview", conflict.Error.Code);
            Customer actual = Assert.Single(await context.Set<Customer>().AsNoTracking()
                .Where(row => row.NationalCode == nationalCode).ToListAsync(ct));
            Assert.Equal(file.Id, actual.Id);
            Assert.Equal(350, actual.CreditLimit);
            CustomerMembership membership = Assert.Single(await context.Set<CustomerMembership>().AsNoTracking()
                .Where(row => row.CustomerId == file.Id).ToListAsync(ct));
            Assert.Equal(user, membership.UserId);
        }
        finally
        {
            await context.Set<CustomerMembership>().Where(row => row.CustomerId == file.Id).ExecuteDeleteAsync(ct);
            await context.Set<Customer>().Where(row => row.Id == file.Id).ExecuteDeleteAsync(ct);
        }
    }

    private static void AssertSuccess(Result result) => Assert.True(result.IsSuccess, result.Error.Code);

    private sealed class TestClock : IDateTimeProvider
    {
        public DateTime Now => UtcNow;
        public DateTime UtcNow => DateTime.UtcNow;
    }
}
