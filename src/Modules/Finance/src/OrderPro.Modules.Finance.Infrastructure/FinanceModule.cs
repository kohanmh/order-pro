using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Domain.CreditLedgers;
using OrderPro.Modules.Finance.Domain.CreditNotes;
using OrderPro.Modules.Finance.Domain.CreditReservations;
using OrderPro.Modules.Finance.Domain.FinanceMutationReceipts;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;
using OrderPro.Modules.Finance.Domain.ReconciliationRuns;
using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Finance.Application.Abstractions.Customers;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Abstractions.Wallets;
using OrderPro.Modules.Finance.Infrastructure.Customers;
using OrderPro.Modules.Finance.Infrastructure.Database;
using OrderPro.Modules.Finance.Infrastructure.Finance;
using OrderPro.Modules.Finance.Infrastructure.Invoices;
using OrderPro.Modules.Finance.Infrastructure.Wallets;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.BuildingBlocks.Application.Messaging;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.Modules.Finance.Infrastructure.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using MassTransit;
using OrderPro.Modules.Finance.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.Modules.Finance.IntegrationEvents;

namespace OrderPro.Modules.Finance.Infrastructure;

public static class FinanceModule
{
    public static IServiceCollection AddFinanceModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDomainEventHandlers();
        services.AddIntegrationEventHandlers();
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.AddInfrastructure(configuration);

        return services;
    }

    public static void ConfigureConsumers(IRegistrationConfigurator registrationConfigurator, string instanceId)
    {
        registrationConfigurator.AddConsumer<IntegrationEventConsumer<InvoiceIssuanceRequestedIntegrationEvent>>()
            .Endpoint(c => c.InstanceId = instanceId);
    }

    private static void AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        string databaseConnectionString = configuration.GetConnectionString("WriteDatabase")!;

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

        services.AddDbContext<FinanceDbContext>((sp, options) =>
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Finance))
                .AddInterceptors(sp.GetRequiredService<InsertOutboxMessagesInterceptor>()));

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
        services.AddScoped<IReconciliationRunRepository, ReconciliationRunRepository>();
        services.Configure<WalletReceiptStorageOptions>(configuration.GetSection(WalletReceiptStorageOptions.SectionName));
        services.AddSingleton<IWalletReceiptStore, FileSystemWalletReceiptStore>();

        services.Configure<OutboxOptions>(configuration.GetSection("Finance:Outbox"));
        services.ConfigureOptions<ConfigureProcessOutboxJob>();
        services.Configure<InboxOptions>(configuration.GetSection("Finance:Inbox"));
        services.ConfigureOptions<ConfigureProcessInboxJob>();
    }

    private static void AddDomainEventHandlers(this IServiceCollection services)
    {
        Type[] domainEventHandlers = Application.AssemblyReference.Assembly
            .GetTypes()
            .Where(t => t.IsAssignableTo(typeof(IDomainEventHandler)))
            .ToArray();

        foreach (Type domainEventHandler in domainEventHandlers)
        {
            services.TryAddScoped(domainEventHandler);

            Type domainEvent = domainEventHandler
                .GetInterfaces()
                .Single(i => i.IsGenericType)
                .GetGenericArguments()
                .Single();

            Type closedIdempotentHandler = typeof(IdempotentDomainEventHandler<>).MakeGenericType(domainEvent);

            services.Decorate(domainEventHandler, closedIdempotentHandler);
        }
    }

    private static void AddIntegrationEventHandlers(this IServiceCollection services)
    {
        Type[] integrationEventHandlers = Presentation.AssemblyReference.Assembly
            .GetTypes()
            .Where(t => t.IsAssignableTo(typeof(IIntegrationEventHandler)))
            .ToArray();

        foreach (Type integrationEventHandler in integrationEventHandlers)
        {
            services.TryAddScoped(integrationEventHandler);

            Type integrationEvent = integrationEventHandler
                .GetInterfaces()
                .Single(i => i.IsGenericType)
                .GetGenericArguments()
                .Single();

            Type closedIdempotentHandler =
                typeof(IdempotentIntegrationEventHandler<>).MakeGenericType(integrationEvent);

            services.Decorate(integrationEventHandler, closedIdempotentHandler);
        }
    }
}
