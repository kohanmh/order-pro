using Microsoft.Extensions.Http.Resilience;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Assistant.Application.Abstractions.Assistant;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Abstractions.Customers;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Directory;
using OrderPro.Modules.Assistant.Application.Abstractions.Finance;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Llm;
using OrderPro.Modules.Assistant.Application.Abstractions.Identity;
using OrderPro.Modules.Assistant.Application.Abstractions.Ordering;
using OrderPro.Modules.Assistant.Application.Abstractions.Pricing;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Catalog;
using OrderPro.Modules.Assistant.Infrastructure.Customers;
using OrderPro.Modules.Assistant.Infrastructure.Database;
using OrderPro.Modules.Assistant.Infrastructure.Directory;
using OrderPro.Modules.Assistant.Infrastructure.Finance;
using OrderPro.Modules.Assistant.Infrastructure.Http;
using OrderPro.Modules.Assistant.Infrastructure.Jobs;
using OrderPro.Modules.Assistant.Infrastructure.Llm;
using OrderPro.Modules.Assistant.Infrastructure.Identity;
using OrderPro.Modules.Assistant.Infrastructure.Ordering;
using OrderPro.Modules.Assistant.Infrastructure.Persistence;
using OrderPro.Modules.Assistant.Infrastructure.Pricing;
using OrderPro.Modules.Assistant.Infrastructure.Safety;
using OrderPro.Modules.Assistant.Infrastructure.Tools;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace OrderPro.Modules.Assistant.Infrastructure;

public static class AssistantModule
{
    private static readonly TimeSpan LlmAttemptTimeout = TimeSpan.FromSeconds(180);
    private static readonly TimeSpan LlmTotalTimeout = TimeSpan.FromSeconds(186);
    private static readonly TimeSpan LlmHttpClientTimeout = TimeSpan.FromSeconds(190);

    public static IServiceCollection AddAssistantModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.Configure<AssistantOrderingOptions>(configuration.GetSection(AssistantOrderingOptions.SectionName));
        services.Configure<AssistantCustomersOptions>(configuration.GetSection(AssistantCustomersOptions.SectionName));
        services.Configure<AssistantCatalogOptions>(configuration.GetSection(AssistantCatalogOptions.SectionName));
        services.Configure<AssistantPricingOptions>(configuration.GetSection(AssistantPricingOptions.SectionName));
        services.Configure<AssistantFinanceOptions>(configuration.GetSection(AssistantFinanceOptions.SectionName));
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
                RelatedStoreMinSample = llm.RelatedStoreMinSample > 0 ? llm.RelatedStoreMinSample : 3
            };
        });

        services.AddScoped<IClaimGuard, ClaimGuard>();
        services.AddScoped<IAssistantRateLimiter, CacheAssistantRateLimiter>();
        services.AddScoped<IAssistantToolRegistry, AssistantToolRegistry>();
        services.AddScoped<IAssistantDirectoryClient, HttpAssistantDirectoryClient>();
        services.AddScoped<IAssistantHttpGateway, HttpAssistantGateway>();
        services.AddScoped<IAssistantTurnRunner, AssistantTurnRunner>();
        services.AddScoped<IAssistantAnalytics, HttpAssistantAnalytics>();
        services.AddScoped<IAssistantOutbound, HttpAssistantOutbound>();
        services.AddHttpContextAccessor();
        services.AddTransient<AuthTokenHandler>();
        services.ConfigureOptions<ConfigureAssistantRetentionJob>();
        RegisterPeerClient(services, configuration, "Assistant.Inventory", "Assistant:Inventory");
        RegisterPeerClient(services, configuration, "Assistant.SalesAi", "Assistant:SalesAi");
        RegisterPeerClient(services, configuration, "Assistant.Engagement", "Assistant:Engagement");
        RegisterPeerClient(services, configuration, "Assistant.FieldSales", "Assistant:FieldSales");
        RegisterPeerClient(services, configuration, "Assistant.Notification", "Assistant:Notification");
        RegisterPeerClient(services, configuration, "Assistant.MarketingIntel", "Assistant:MarketingIntel");

        RegisterHttpClient<IRuntimeSettingsClient, HttpRuntimeSettingsClient, AssistantOrderingOptions>(
            services,
            "Assistant.Identity",
            AssistantOrderingOptions.SectionName,
            options => options.BaseUrl)
            .AddHttpMessageHandler<AuthTokenHandler>();
        RegisterHttpClient<IOrderCheckout, HttpOrderCheckout, AssistantOrderingOptions>(
            services,
            "Assistant.Ordering",
            AssistantOrderingOptions.SectionName,
            options => options.BaseUrl);
        RegisterHttpClient<IAssistantOrderingClient, HttpAssistantOrderingClient, AssistantOrderingOptions>(
            services,
            "Assistant.OrderingClient",
            AssistantOrderingOptions.SectionName,
            options => options.BaseUrl);
        RegisterHttpClient<ICustomerStoreAccess, HttpCustomerStoreAccess, AssistantCustomersOptions>(
            services,
            "Assistant.Customers",
            AssistantCustomersOptions.SectionName,
            options => options.BaseUrl);
        RegisterHttpClient<IAssistantCatalogClient, HttpAssistantCatalogClient, AssistantCatalogOptions>(
            services,
            "Assistant.Catalog",
            AssistantCatalogOptions.SectionName,
            options => options.BaseUrl);
        RegisterHttpClient<IAssistantPricingClient, HttpAssistantPricingClient, AssistantPricingOptions>(
            services,
            "Assistant.Pricing",
            AssistantPricingOptions.SectionName,
            options => options.BaseUrl);
        RegisterHttpClient<IAssistantFinanceClient, HttpAssistantFinanceClient, AssistantFinanceOptions>(
            services,
            "Assistant.Finance",
            AssistantFinanceOptions.SectionName,
            options => options.BaseUrl);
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

        services.AddDbContext<AssistantDbContext>(options =>
            options.UseSqlServer(
                configuration.GetConnectionString("WriteDatabase")!,
                sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Assistant)));
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AssistantDbContext>());
        services.AddScoped<IAssistantRepository, AssistantRepository>();
        return services;
    }

    private static IHttpClientBuilder RegisterHttpClient<TClient, TImplementation, TOptions>(
        IServiceCollection services,
        string name,
        string sectionName,
        Func<TOptions, string?> baseUrl)
        where TClient : class
        where TImplementation : class, TClient
        where TOptions : class
    {
        return services.AddHttpClient<TClient, TImplementation>(name, (serviceProvider, httpClient) =>
        {
            TOptions options = serviceProvider.GetRequiredService<IOptions<TOptions>>().Value;
            string? configured = baseUrl(options);
            if (!Uri.TryCreate(configured, UriKind.Absolute, out Uri? baseAddress))
            {
                throw new InvalidOperationException($"{sectionName}:BaseUrl is required.");
            }

            string absolute = baseAddress.AbsoluteUri;
            if (!absolute.EndsWith('/'))
            {
                absolute += "/";
            }

            httpClient.BaseAddress = new Uri(absolute, UriKind.Absolute);
            httpClient.Timeout = TimeSpan.FromSeconds(30);
        });
    }

    private static void RegisterPeerClient(
        IServiceCollection services,
        IConfiguration configuration,
        string name,
        string sectionName)
    {
        services.AddHttpClient(name, httpClient =>
        {
            string? configured = configuration[$"{sectionName}:BaseUrl"]
                ?? configuration["Assistant:Ordering:BaseUrl"];
            if (!Uri.TryCreate(configured, UriKind.Absolute, out Uri? baseAddress))
            {
                throw new InvalidOperationException($"{sectionName}:BaseUrl is required.");
            }

            string absolute = baseAddress.AbsoluteUri;
            if (!absolute.EndsWith('/'))
            {
                absolute += "/";
            }

            httpClient.BaseAddress = new Uri(absolute, UriKind.Absolute);
            httpClient.Timeout = TimeSpan.FromSeconds(30);
        });
    }
}
