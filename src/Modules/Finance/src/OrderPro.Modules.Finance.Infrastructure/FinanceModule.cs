using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Finance.Application.Abstractions.Customers;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Domain.CreditNotes;
using OrderPro.Modules.Finance.Domain.Credits;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Mutations;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Infrastructure.Customers;
using OrderPro.Modules.Finance.Infrastructure.Database;
using OrderPro.Modules.Finance.Infrastructure.Finance;
using OrderPro.Modules.Finance.Infrastructure.Invoices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Presentation.Versioning;

namespace OrderPro.Modules.Finance.Infrastructure;

public static class FinanceModule
{
    public static IServiceCollection AddFinanceModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.AddInfrastructure(configuration);

        return services;
    }

    private static void AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        string databaseConnectionString = configuration.GetConnectionString("Database")!;

        services.Configure<CustomersClientOptions>(configuration.GetSection(CustomersClientOptions.SectionName));
        services
            .AddHttpClient<ICustomerFinancialAccessClient, CustomerFinancialAccessClient>(
                "Finance.Customers",
                (serviceProvider, httpClient) =>
                {
                    CustomersClientOptions options = serviceProvider
                        .GetRequiredService<IOptions<CustomersClientOptions>>().Value;
                    if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out Uri? baseAddress))
                    {
                        throw new InvalidOperationException("Finance:Customers:BaseUrl is required.");
                    }

                    string absolute = baseAddress.AbsoluteUri;
                    if (!absolute.EndsWith('/'))
                    {
                        absolute += "/";
                    }

                    httpClient.BaseAddress = new Uri(absolute, UriKind.Absolute);
                    httpClient.Timeout = TimeSpan.FromSeconds(5);
                });

        services.AddDbContext<FinanceDbContext>(options =>
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Finance)));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<FinanceDbContext>());
        services.AddScoped<ICreditAccountRepository, CreditAccountRepository>();
        services.AddScoped<ICreditReservationRepository, CreditReservationRepository>();
        services.AddScoped<ICreditLedgerRepository, CreditLedgerRepository>();
        services.AddScoped<IWalletRepository, WalletRepository>();
        services.AddScoped<IWalletLedgerRepository, WalletLedgerRepository>();
        services.AddScoped<IWalletTopUpRepository, WalletTopUpRepository>();
        services.AddScoped<IWalletTransactionRepository, WalletTransactionRepository>();
        services.AddScoped<IInvoiceRepository, InvoiceRepository>();
        services.AddScoped<IPaymentEntryRepository, PaymentEntryRepository>();
        services.AddScoped<ICreditNoteRepository, CreditNoteRepository>();
        services.AddScoped<IFinanceMutationReceiptRepository, FinanceMutationReceiptRepository>();
    }
}
