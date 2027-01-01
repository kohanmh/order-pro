using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Assistant.Application.Conversations.Queries;
using OrderPro.Modules.Assistant.Application.Turns.Queries;
using OrderPro.Modules.Assistant.Application.Messages.Queries;
using OrderPro.Modules.Assistant.Application.Memories.Queries;
using Microsoft.Extensions.Http.Resilience;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Assistant.Infrastructure.Database.Commands;
using OrderPro.Modules.Assistant.Infrastructure.Database.Queries;
using OrderPro.Modules.Assistant.Application.Abstractions.Assistant;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Llm;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Database;
using OrderPro.Modules.Assistant.Infrastructure.Http;
using OrderPro.Modules.Assistant.Infrastructure.Jobs;
using OrderPro.Modules.Assistant.Infrastructure.Llm;
using OrderPro.Modules.Assistant.Application.Ordering;
using OrderPro.Modules.Assistant.Infrastructure.Safety;
using OrderPro.Modules.Assistant.Application.Tools;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace OrderPro.Modules.Assistant.Infrastructure;

public static class DependencyInjection
{
    private static readonly TimeSpan LlmAttemptTimeout = TimeSpan.FromSeconds(180);
    private static readonly TimeSpan LlmTotalTimeout = TimeSpan.FromSeconds(186);
    private static readonly TimeSpan LlmHttpClientTimeout = TimeSpan.FromSeconds(190);

    public static IServiceCollection AddAssistantInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AssistantLlmOptions>(configuration.GetSection(AssistantLlmOptions.SectionName));
        services.Configure<AssistantRateLimitOptions>(configuration.GetSection(AssistantRateLimitOptions.SectionName));
        services.AddSingleton(sp =>
        {
            AssistantLlmOptions llm = sp.GetRequiredService<IOptions<AssistantLlmOptions>>().Value;
            return new AssistantRuntimeOptions
            {
                LeaseSeconds = llm.LeaseSeconds,
                MaxRounds = llm.MaxRounds,
                MaxToolCalls = llm.MaxToolCalls,
                MaxHistoryMessages = llm.MaxHistoryMessages,
                MemoryContextLimit = llm.MemoryContextLimit,
                TimeoutSeconds = llm.TimeoutSeconds,
                TurnDeadlineSeconds = llm.TurnDeadlineSeconds,
                SuggestionSearchPages = llm.SuggestionSearchPages > 0 ? llm.SuggestionSearchPages : 3,
                SuggestionSearchPageSize = llm.SuggestionSearchPageSize > 0 ? llm.SuggestionSearchPageSize : 24,
                SuggestionPerGroupLimit = llm.SuggestionPerGroupLimit > 0 ? llm.SuggestionPerGroupLimit : 4,
                RelatedStoreMinSample = llm.RelatedStoreMinSample > 0 ? llm.RelatedStoreMinSample : 3,
                SuggestionRankWeights = new AssistantSuggestionRankWeights
                {
                    Relevance = llm.RankWeightRelevance > 0 ? llm.RankWeightRelevance : 0.30,
                    StoreHistory = llm.RankWeightStoreHistory > 0 ? llm.RankWeightStoreHistory : 0.25,
                    Neighbourhood = llm.RankWeightNeighbourhood > 0 ? llm.RankWeightNeighbourhood : 0.15,
                    RealDiscount = llm.RankWeightRealDiscount > 0 ? llm.RankWeightRealDiscount : 0.15,
                    RepurchaseLikelihood = llm.RankWeightRepurchase > 0 ? llm.RankWeightRepurchase : 0.10,
                    GlobalPopularity = llm.RankWeightGlobalPopularity > 0 ? llm.RankWeightGlobalPopularity : 0.05
                }
            };
        });

        services.AddScoped<IClaimGuard, ClaimGuard>();
        services.AddScoped<IAssistantRateLimiter, CacheAssistantRateLimiter>();
        services.AddScoped<AssistantPurchaseHistoryCache>();
        services.AddScoped<IAssistantToolRegistry, AssistantToolRegistry>();
        services.AddScoped<CatalogPublicApiGateway>();
        services.AddScoped<InventoryPublicApiGateway>();
        services.AddScoped<FieldSalesPublicApiGateway>();
        services.AddScoped<IAssistantHttpGateway, HttpAssistantGateway>();
        services.AddScoped<IAssistantTurnRunner, AssistantTurnRunner>();
        services.AddScoped<IAssistantAnalytics, PublicApiAssistantAnalytics>();
        services.AddScoped<IAssistantTurnMetrics, LoggingAssistantTurnMetrics>();
        services.AddScoped<IAssistantOutbound, AssistantNotificationOutbound>();
        services.AddHttpContextAccessor();
        services.ConfigureOptions<ConfigureAssistantRetentionJob>();
        services.AddScoped<SalesAiPublicApiGateway>();


        IHttpClientBuilder llmClient = services.AddHttpClient<IAssistantLlmClient, HttpAssistantLlmClient>(
            "Assistant.Llm",
            (serviceProvider, httpClient) =>
            {
                AssistantLlmOptions options = serviceProvider.GetRequiredService<IOptions<AssistantLlmOptions>>().Value;
                if (string.IsNullOrWhiteSpace(options.BaseUrl)
                    || !Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out Uri? baseAddress))
                {
                    httpClient.BaseAddress = new Uri("http://127.0.0.1/");
                    httpClient.Timeout = LlmHttpClientTimeout;
                    return;
                }

                string absolute = baseAddress.AbsoluteUri;
                if (!absolute.EndsWith('/'))
                {
                    absolute += "/";
                }

                httpClient.BaseAddress = new Uri(absolute, UriKind.Absolute);
                httpClient.Timeout = LlmHttpClientTimeout;
            });
#pragma warning disable EXTEXP0001 // named LLM client must drop the host 10s hedging pipeline
        llmClient.RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
        llmClient.AddStandardHedgingHandler().Configure(static options =>
        {
            options.Hedging.ShouldHandle = static _ => ValueTask.FromResult(false);
            options.Endpoint.Timeout.Timeout = LlmAttemptTimeout;
            options.Endpoint.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(370);
            options.TotalRequestTimeout.Timeout = LlmTotalTimeout;
        });

        (string readConnection, string writeConnection) = DbConnectionFactory.GetRequiredIsolatedConnectionStrings(configuration);
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(AssistantQueryModule), (_, _) => new DbConnectionFactory(readConnection));
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(AssistantWriteModule), (_, _) => new DbConnectionFactory(writeConnection));
        services.AddModuleReadPersistence<AssistantQueryModule>(
            configuration, "Assistant", Schemas.Assistant, typeof(AssistantDbContext).Assembly,
            scanRepositories: false, normalizedSearchParameters: [], enforceSchemaOwnership: true, useKeyedReadConnection: true);
        services.AddDbContext<AssistantDbContext>((provider, options) =>
            options.UseSqlServer(writeConnection,
                sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Assistant)).AddModuleDomainOutbox<AssistantDbContext>(provider));
        services.AddModuleCommandPersistence<AssistantDbContext, IUnitOfWork, AssistantUnitOfWork>();
        services.AddModuleMessaging<AssistantWriteModule, AssistantDbContext, IUnitOfWork>(
            new ModuleMessagingRoutes(Schemas.Assistant), new ModuleMessagingOptions(),
            Application.AssemblyReference.Assembly, startWorkers: false);
        services.AddScoped<IConversationQueryRepository, Conversations.Queries.ConversationQueryRepository>();
        services.AddScoped<IAgentTurnQueryRepository, Turns.Queries.AgentTurnQueryRepository>();
        services.AddScoped<IConversationMessageQueryRepository, Messages.Queries.ConversationMessageQueryRepository>();
        services.AddScoped<ICustomerMemoryQueryRepository, Memories.Queries.CustomerMemoryQueryRepository>();
        services.AddScoped<IConversationCommandRepository, Conversations.Commands.ConversationCommandRepository>();
        services.AddScoped<IAgentTurnCommandRepository, Turns.Commands.AgentTurnCommandRepository>();
        services.AddScoped<IConversationMessageCommandRepository, Messages.Commands.ConversationMessageCommandRepository>();
        services.AddScoped<ICustomerMemoryCommandRepository, Memories.Commands.CustomerMemoryCommandRepository>();
        services.AddScoped<ICheckoutPreviewCommandRepository, CheckoutPreviews.Commands.CheckoutPreviewCommandRepository>();
        return services;
    }

}
