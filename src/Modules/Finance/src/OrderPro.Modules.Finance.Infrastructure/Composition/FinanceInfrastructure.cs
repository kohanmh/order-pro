using OrderPro.Modules.Finance.Application.Abstractions.Idempotency;
using OrderPro.Modules.Finance.Application.Invoices.Events;
using OrderPro.Modules.Finance.Domain.Invoices.Events;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Domain.CreditLedgers;
using OrderPro.Modules.Finance.Domain.CreditNotes;
using OrderPro.Modules.Finance.Domain.CreditReservations;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;
using OrderPro.Modules.Finance.Domain.ReconciliationRuns;
using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Abstractions.Wallets;
using OrderPro.Modules.Finance.Infrastructure.Database;
using OrderPro.Modules.Finance.Infrastructure.Finance;
using OrderPro.Modules.Finance.Infrastructure.Invoices;
using OrderPro.Modules.Finance.Infrastructure.Wallets;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.Modules.Finance.IntegrationEvents;

namespace OrderPro.Modules.Finance.Infrastructure;

public static class FinanceInfrastructure
{
    public static void AddFinanceInfrastructure(this IServiceCollection services, IConfiguration configuration, System.Reflection.Assembly presentation)
    {
        (string readConnectionString, string databaseConnectionString) = DbConnectionFactory.GetRequiredIsolatedConnectionStrings(configuration);
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(FinanceQueryModule), (_, _) => new DbConnectionFactory(readConnectionString));
        services.AddModuleReadPersistence<FinanceQueryModule>(configuration, "finance", Schemas.Finance,
            typeof(FinanceInfrastructure).Assembly, scanRepositories: true, normalizedSearchParameters: [],
            enforceSchemaOwnership: true, useKeyedReadConnection: true);

        services.AddDbContext<FinanceDbContext>((sp, options) =>
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Finance))
                .AddModuleDomainOutbox<FinanceDbContext>(sp));

        services.AddModuleCommandPersistence<FinanceDbContext, IUnitOfWork, FinanceUnitOfWork>();
        services.AddScoped<ICreditAccountCommandRepository, CreditAccountRepository>();
        services.AddScoped<ICreditReservationCommandRepository, CreditReservationRepository>();
        services.AddScoped<ICreditLedgerCommandRepository, CreditLedgerRepository>();
        services.AddScoped<IWalletCommandRepository, WalletRepository>();
        services.AddScoped<IWalletLedgerCommandRepository, WalletLedgerRepository>();
        services.AddScoped<IWalletTopUpCommandRepository, WalletTopUpRepository>();
        services.AddScoped<IWalletTransactionCommandRepository, WalletTransactionRepository>();
        services.AddScoped<IInvoiceCommandRepository, InvoiceRepository>();
        services.AddScoped<IPaymentEntryCommandRepository, PaymentEntryRepository>();
        services.AddScoped<ICreditNoteCommandRepository, CreditNoteRepository>();
        services.AddModuleBusinessIdempotency<FinanceWriteModule, FinanceDbContext, FinanceIdempotencyPolicy>();
        services.AddScoped<IReconciliationRunCommandRepository, ReconciliationRunRepository>();
        services.Configure<WalletReceiptStorageOptions>(configuration.GetSection(WalletReceiptStorageOptions.SectionName));
        services.AddSingleton<IWalletReceiptStore, FileSystemWalletReceiptStore>();

        services.AddScoped<InvoiceIssuedDomainEventHandler>();
        foreach (Type handler in presentation.GetTypes().Where(type => !type.IsAbstract && type.IsAssignableTo(typeof(IIntegrationEventHandler))))
        {
            services.TryAddScoped(handler);
        }
        var routes = new ModuleMessagingRoutes("finance", preserveLegacyTypedInbox: true);
        routes.AddInboxHandler<InvoiceIssuanceRequestedIntegrationEvent>(presentation, "ordering", "finance.invoice-issuance-requested");
        routes.AddDomainHandler<InvoiceIssuedDomainEvent, InvoiceIssuedDomainEventHandler>();
        routes.AddOutgoing<InvoiceIssuedIntegrationEvent>();
        routes.AddOutgoing<InvoiceIssuanceFailedIntegrationEvent>();
        services.AddModuleMessaging<FinanceWriteModule, FinanceDbContext, IUnitOfWork>(routes, GetMessagingOptions(configuration), presentation);
    }

    public static ModuleMessagingOptions GetMessagingOptions(IConfiguration configuration)
    {
        var options = new ModuleMessagingOptions { Delivery = new() { BatchSize = 50, PollMilliseconds = 5_000 } };
        configuration.GetSection("Finance:Messaging:Unified").Bind(options);
        return options;
    }

    public static void ConfigureConsumers(IRegistrationConfigurator registration, string instanceId, ModuleMessagingOptions options)
    {
        registration.AddModuleEnvelopeConsumer<FinanceDbContext, IUnitOfWork>("finance", options);
        registration.AddModuleContractConsumer<FinanceDbContext, IUnitOfWork, InvoiceIssuanceRequestedIntegrationEvent>("invoice-issuance-requested-integration-event", instanceId);
    }
}
