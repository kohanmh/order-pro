using OrderPro.Modules.MarketingIntel.Infrastructure.Authorization;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.MarketingIntel.Infrastructure.Audit.Commands;
using OrderPro.Modules.MarketingIntel.Infrastructure.Blacklist.Commands;
using OrderPro.Modules.MarketingIntel.Infrastructure.Campaigns.CampaignExecutions.Commands;
using OrderPro.Modules.MarketingIntel.Infrastructure.Campaigns.Commands;
using OrderPro.Modules.MarketingIntel.Infrastructure.Campaigns.ContentDrafts.Commands;
using OrderPro.Modules.MarketingIntel.Infrastructure.Campaigns.Deliveries.Commands;
using OrderPro.Modules.MarketingIntel.Infrastructure.Consents.Commands;
using OrderPro.Modules.MarketingIntel.Infrastructure.CustomerEvents.Commands;
using OrderPro.Modules.MarketingIntel.Infrastructure.Experiments.Commands;
using OrderPro.Modules.MarketingIntel.Infrastructure.FeatureSnapshots.Commands;
using OrderPro.Modules.MarketingIntel.Infrastructure.Journeys.Commands;
using OrderPro.Modules.MarketingIntel.Infrastructure.Journeys.JourneyRuns.Commands;
using OrderPro.Modules.MarketingIntel.Infrastructure.KillSwitches.Commands;
using OrderPro.Modules.MarketingIntel.Infrastructure.Models.Commands;
using OrderPro.Modules.MarketingIntel.Infrastructure.Rfm.Commands;
using OrderPro.Modules.MarketingIntel.Infrastructure.Scores.Commands;
using OrderPro.Modules.MarketingIntel.Infrastructure.Segments.Commands;
using OrderPro.Modules.MarketingIntel.Infrastructure.Webhooks.Commands;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Commands;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Webhooks;
using OrderPro.Modules.MarketingIntel.Infrastructure.Webhooks;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Inventory;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Ordering;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Security;
using OrderPro.Modules.MarketingIntel.Infrastructure.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;

namespace OrderPro.Modules.MarketingIntel.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddMarketingIntelInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<MarketingIntelOptions>(configuration.GetSection(MarketingIntelOptions.SectionName));
        services.AddHttpContextAccessor();
        services.AddScoped<IMarketingIntelCaller, MarketingIntelCaller>();
        services.AddScoped<IOrderStatsClient, OrderingPublicApiStatsClient>();
        services.AddScoped<IInventoryStockClient, InventoryPublicApiStockClient>();
        services.AddScoped<IRuntimeSettingsClient, LegacyAnonymousRuntimeSettingsClient>();
        services.AddScoped<IUserDirectoryClient, IdentityUserDirectoryClient>();
        services.AddScoped<IHostDirectory, PublicApiHostDirectory>();
        (string readConnection, string writeConnection) = DbConnectionFactory.GetRequiredIsolatedConnectionStrings(configuration);
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(MarketingIntelQueryModule), (_, _) => new DbConnectionFactory(readConnection));
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(MarketingIntelWriteModule), (_, _) => new DbConnectionFactory(writeConnection));
        services.AddModuleReadPersistence<MarketingIntelQueryModule>(
            configuration, "MarketingIntel", Schemas.MarketingIntel, typeof(MarketingIntelDbContext).Assembly,
            scanRepositories: true, normalizedSearchParameters: [], enforceSchemaOwnership: true, useKeyedReadConnection: true);
        services.AddDbContext<MarketingIntelDbContext>((provider, options) =>
            options.UseSqlServer(
                writeConnection,
                sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.MarketingIntel))
                .AddModuleDomainOutbox<MarketingIntelDbContext>(provider));
        services.AddModuleCommandPersistence<MarketingIntelDbContext, IUnitOfWork, MarketingIntelUnitOfWork>();
        services.AddModuleMessaging<MarketingIntelWriteModule, MarketingIntelDbContext, IUnitOfWork>(
            new ModuleMessagingRoutes(Schemas.MarketingIntel), new ModuleMessagingOptions(),
            Application.AssemblyReference.Assembly, startWorkers: false);
        services.AddHttpClient("MarketingIntel.Webhooks", httpClient =>
        {
            httpClient.Timeout = TimeSpan.FromSeconds(5);
        });
        services.AddScoped<IOutboundWebhookDispatcher, OutboundWebhookDispatcher>();
        services.AddScoped<ICustomerEventCommandRepository, CustomerEventCommandRepository>();
        services.AddScoped<IConsentRecordCommandRepository, ConsentRecordCommandRepository>();
        services.AddScoped<IKillSwitchCommandRepository, KillSwitchCommandRepository>();
        services.AddScoped<IBlacklistEntryCommandRepository, BlacklistEntryCommandRepository>();
        services.AddScoped<ISegmentDefinitionCommandRepository, SegmentDefinitionCommandRepository>();
        services.AddScoped<ISegmentMembershipCommandRepository, SegmentMembershipCommandRepository>();
        services.AddScoped<IIntelCampaignCommandRepository, IntelCampaignCommandRepository>();
        services.AddScoped<ICampaignAssignmentCommandRepository, CampaignAssignmentCommandRepository>();
        services.AddScoped<IJourneyDefinitionCommandRepository, JourneyDefinitionCommandRepository>();
        services.AddScoped<IExperimentDefinitionCommandRepository, ExperimentDefinitionCommandRepository>();
        services.AddScoped<ICustomerScoreCommandRepository, CustomerScoreCommandRepository>();
        services.AddScoped<IContentDraftCommandRepository, ContentDraftCommandRepository>();
        services.AddScoped<IOutboundWebhookCommandRepository, OutboundWebhookCommandRepository>();
        services.AddScoped<IChannelDeliveryLogCommandRepository, ChannelDeliveryLogCommandRepository>();
        services.AddScoped<ICampaignExecutionCommandRepository, CampaignExecutionCommandRepository>();
        services.AddScoped<IJourneyRunCommandRepository, JourneyRunCommandRepository>();
        services.AddScoped<IIntelAuditLogCommandRepository, IntelAuditLogCommandRepository>();
        services.AddScoped<ICustomerFeatureSnapshotCommandRepository, CustomerFeatureSnapshotCommandRepository>();
        services.AddScoped<ICustomerRfmCommandRepository, CustomerRfmCommandRepository>();
        services.AddScoped<IModelRegistryCommandRepository, ModelRegistryCommandRepository>();
        return services;
    }
}
