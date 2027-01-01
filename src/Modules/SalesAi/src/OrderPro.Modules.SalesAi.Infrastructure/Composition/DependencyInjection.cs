using OrderPro.Modules.SalesAi.Infrastructure.Authorization;
using OrderPro.Modules.SalesAi.Infrastructure.Briefings.Commands;
using OrderPro.Modules.SalesAi.Infrastructure.Decisions.Commands;
using OrderPro.Modules.SalesAi.Infrastructure.Offers.Commands;
using OrderPro.Modules.SalesAi.Infrastructure.Opportunities.Commands;
using OrderPro.Modules.SalesAi.Infrastructure.Policies.Commands;
using OrderPro.Modules.SalesAi.Infrastructure.Visits.Commands;
using OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Application.Abstractions.Identity;
using OrderPro.Modules.SalesAi.Application.Abstractions.Marketing;
using OrderPro.Modules.SalesAi.Application.Abstractions.Notification;
using OrderPro.Modules.SalesAi.Infrastructure.Notification;
using OrderPro.Modules.SalesAi.Application.Abstractions.Ordering;
using OrderPro.Modules.SalesAi.Domain;
using OrderPro.Modules.SalesAi.Infrastructure.Database;
using OrderPro.Modules.SalesAi.Infrastructure.Http;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Commands;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace OrderPro.Modules.SalesAi.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddSalesAiInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        (string readConnection, string writeConnection) = DbConnectionFactory.GetRequiredIsolatedConnectionStrings(configuration);
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(SalesAiQueryModule), (_, _) => new DbConnectionFactory(readConnection));
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(SalesAiWriteModule), (_, _) => new DbConnectionFactory(writeConnection));
        services.AddModuleReadPersistence<SalesAiQueryModule>(
            configuration, "SalesAi", Schemas.SalesAi, typeof(SalesAiDbContext).Assembly,
            scanRepositories: false, normalizedSearchParameters: [], enforceSchemaOwnership: true, useKeyedReadConnection: true);
        services.AddDbContext<SalesAiDbContext>((provider, options) =>
            options.UseSqlServer(writeConnection,
                sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.SalesAi))
                .AddModuleDomainOutbox<SalesAiDbContext>(provider));
        services.AddModuleCommandPersistence<SalesAiDbContext, IUnitOfWork, SalesAiUnitOfWork>();
        services.AddModuleMessaging<SalesAiWriteModule, SalesAiDbContext, IUnitOfWork>(
            new ModuleMessagingRoutes(Schemas.SalesAi), new ModuleMessagingOptions(),
            Application.AssemblyReference.Assembly, startWorkers: false);
        services.AddScoped<IDailySalesBriefingCommandRepository, DailySalesBriefingCommandRepository>();
        services.AddScoped<ISalesDecisionCommandRepository, SalesDecisionCommandRepository>();
        services.AddScoped<IPersonalizedOfferCommandRepository, PersonalizedOfferCommandRepository>();
        services.AddScoped<IPersonalizedOfferEventCommandRepository, PersonalizedOfferEventCommandRepository>();
        services.AddScoped<ISalesOpportunityCommandRepository, SalesOpportunityCommandRepository>();
        services.AddScoped<ISalesPolicyCommandRepository, SalesPolicyCommandRepository>();
        services.AddScoped<IVisitSlotCommandRepository, VisitSlotCommandRepository>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefing.IGetBriefingQueryRepository, OrderPro.Modules.SalesAi.Infrastructure.Briefings.Queries.GetBriefingQueryRepository>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefings.IGetBriefingsQueryRepository, OrderPro.Modules.SalesAi.Infrastructure.Briefings.Queries.GetBriefingsQueryRepository>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Briefings.Queries.SearchBriefings.ISearchBriefingsQueryRepository, OrderPro.Modules.SalesAi.Infrastructure.Briefings.Queries.SearchBriefingsQueryRepository>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Decisions.Queries.ListDecisions.IListDecisionsQueryRepository, OrderPro.Modules.SalesAi.Infrastructure.Decisions.Queries.ListDecisionsQueryRepository>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Offers.Queries.GetOffer.IGetOfferQueryRepository, OrderPro.Modules.SalesAi.Infrastructure.Offers.Queries.GetOfferQueryRepository>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOfferEvents.IListOfferEventsQueryRepository, OrderPro.Modules.SalesAi.Infrastructure.Offers.Queries.ListOfferEventsQueryRepository>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers.IListOffersQueryRepository, OrderPro.Modules.SalesAi.Infrastructure.Offers.Queries.ListOffersQueryRepository>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Offers.Queries.SearchOffers.ISearchOffersQueryRepository, OrderPro.Modules.SalesAi.Infrastructure.Offers.Queries.SearchOffersQueryRepository>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunities.IGetSalesOpportunitiesQueryRepository, OrderPro.Modules.SalesAi.Infrastructure.Opportunities.Queries.GetSalesOpportunitiesQueryRepository>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunity.IGetSalesOpportunityQueryRepository, OrderPro.Modules.SalesAi.Infrastructure.Opportunities.Queries.GetSalesOpportunityQueryRepository>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Opportunities.Queries.ListOpportunities.IListOpportunitiesQueryRepository, OrderPro.Modules.SalesAi.Infrastructure.Opportunities.Queries.ListOpportunitiesQueryRepository>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Opportunities.Queries.SearchOpportunities.ISearchOpportunitiesQueryRepository, OrderPro.Modules.SalesAi.Infrastructure.Opportunities.Queries.SearchOpportunitiesQueryRepository>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Policies.Queries.GetSalesPolicies.IGetSalesPoliciesQueryRepository, OrderPro.Modules.SalesAi.Infrastructure.Policies.Queries.GetSalesPoliciesQueryRepository>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Policies.Queries.GetSalesPolicy.IGetSalesPolicyQueryRepository, OrderPro.Modules.SalesAi.Infrastructure.Policies.Queries.GetSalesPolicyQueryRepository>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Policies.Queries.ListPolicies.IListPoliciesQueryRepository, OrderPro.Modules.SalesAi.Infrastructure.Policies.Queries.ListPoliciesQueryRepository>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Roi.Queries.GetSalesRoi.IGetSalesRoiQueryRepository, OrderPro.Modules.SalesAi.Infrastructure.Roi.Queries.GetSalesRoiQueryRepository>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Visits.Queries.GetVisit.IGetVisitQueryRepository, OrderPro.Modules.SalesAi.Infrastructure.Visits.Queries.GetVisitQueryRepository>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Visits.Queries.ListVisits.IListVisitsQueryRepository, OrderPro.Modules.SalesAi.Infrastructure.Visits.Queries.ListVisitsQueryRepository>();
        services.AddHttpContextAccessor();
        services.AddScoped<ISalesAiCaller, SalesAiCaller>();
        services.AddScoped<ICatalogProductClient, CatalogProductClient>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Offers.StoreProductPurchasability>();
        services.AddScoped<ICustomerDirectoryClient, CustomerDirectoryClient>();
        services.AddScoped<IUserDirectoryClient, UserDirectoryClient>();
        services.AddScoped<ISalesCartClient, SalesCartClient>();
        services.AddScoped<IMarketingGateClient, MarketingGateClient>();
        services.AddScoped<IVisitSmsClient, VisitSmsClient>();
        return services;
    }
}
