using OrderPro.Modules.Catalog.PublicApi;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Asp.Versioning;
using Asp.Versioning.Builder;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;
using OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;
using OrderPro.Modules.SalesAi.PublicApi.FieldSales;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Bootstrapper;
using OrderPro.Modules.SalesAi.Domain.Briefings;
using OrderPro.Modules.SalesAi.Domain.Decisions;
using OrderPro.Modules.SalesAi.Domain.Offers;
using OrderPro.Modules.SalesAi.Domain.Opportunities;
using OrderPro.Modules.SalesAi.Domain.Policies;
using OrderPro.Modules.SalesAi.Domain.Visits;
using OrderPro.Modules.SalesAi.Infrastructure.Database;
using OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefing;
using OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefings;
using OrderPro.Modules.SalesAi.Application.Briefings.Queries.SearchBriefings;
using OrderPro.Modules.SalesAi.Application.Decisions.Queries.ListDecisions;
using OrderPro.Modules.SalesAi.Application.Offers.Queries.GetOffer;
using OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOfferEvents;
using OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers;
using OrderPro.Modules.SalesAi.Application.Offers.Queries.SearchOffers;
using OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunities;
using OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunity;
using OrderPro.Modules.SalesAi.Application.Opportunities.Queries.ListOpportunities;
using OrderPro.Modules.SalesAi.Application.Opportunities.Queries.SearchOpportunities;
using OrderPro.Modules.SalesAi.Application.Policies.Queries.GetSalesPolicies;
using OrderPro.Modules.SalesAi.Application.Policies.Queries.GetSalesPolicy;
using OrderPro.Modules.SalesAi.Application.Policies.Queries.ListPolicies;
using OrderPro.Modules.SalesAi.Application.Roi.Queries.GetSalesRoi;
using OrderPro.Modules.SalesAi.Application.Visits.Queries.GetVisit;
using OrderPro.Modules.SalesAi.Application.Visits.Queries.ListVisits;

namespace OrderPro.Modules.SalesAi.IntegrationTests.Sql;

public sealed class SalesAiSqlTests
{
    private static readonly string[] FixturePolicies = ["sales-ai:read", "sales-ai:write", "sales-ai:offers:approve", "sales-ai:visits:write"];
    private const string Previous = "20261121042848_Create Database";
    private const string Current = "20270101034131_UnifySalesAiInfrastructure";
    public static bool HasSqlFixture => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SALESAI_TEST_SQL"));

    [Fact(SkipUnless = nameof(HasSqlFixture), Skip = "Set SALESAI_TEST_SQL to an isolated loopback SQL Server master connection.")]
    public async Task All_seven_generic_repositories_and_eighteen_query_ports_use_real_sql()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using SqlFixture fixture = await SqlFixture.CreateAsync(ct);
        using ServiceProvider provider = BuildServices(fixture);
        DateTime now = new(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        Guid actor = Guid.NewGuid(), customer = Guid.NewGuid(), store = Guid.NewGuid(), product = Guid.NewGuid();
        SalesPolicy policy = SalesPolicy.Create("fixture-policy", "{}", now).Value;
        SalesOpportunity opportunity = SalesOpportunity.Open(customer, product, "fixture-opportunity", 0.6m, now, store, actor).Value;
        PersonalizedOffer offer = PersonalizedOffer.Propose(customer, product, 12m, now, store, actor, policy.Id, opportunity.Id, pitch: "fixture-offer").Value;
        var offerEvent = PersonalizedOfferEvent.Record(offer.Id, OfferEventKind.Proposed, now);
        var decision = SalesDecision.Record(SalesDecisionKind.Offer, customer, product, SalesDecisionOutcome.Allowed, "fixture", now);
        DailySalesBriefing briefing = DailySalesBriefing.Write(actor, DateOnly.FromDateTime(now), "fixture-briefing", now).Value;
        VisitSlot visit = VisitSlot.Schedule(actor, customer, now, now.AddHours(1), store, briefingId: briefing.Id, opportunityId: opportunity.Id).Value;

        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IServiceProvider sp = scope.ServiceProvider;
            sp.GetRequiredService<ISalesPolicyCommandRepository>().Add(policy);
            sp.GetRequiredService<ISalesOpportunityCommandRepository>().Add(opportunity);
            sp.GetRequiredService<IPersonalizedOfferCommandRepository>().Add(offer);
            sp.GetRequiredService<IPersonalizedOfferEventCommandRepository>().Add(offerEvent);
            sp.GetRequiredService<ISalesDecisionCommandRepository>().Add(decision);
            sp.GetRequiredService<IDailySalesBriefingCommandRepository>().Add(briefing);
            sp.GetRequiredService<IVisitSlotCommandRepository>().Add(visit);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
        }
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IServiceProvider sp = scope.ServiceProvider;
            Assert.Equal(offerEvent.Id, (await sp.GetRequiredService<IPersonalizedOfferEventCommandRepository>().GetByIdAsync(offerEvent.Id, ct))?.Id);
            Assert.Equal(decision.Id, (await sp.GetRequiredService<ISalesDecisionCommandRepository>().GetByIdAsync(decision.Id, ct))?.Id);
            SalesPolicy? p = await sp.GetRequiredService<ISalesPolicyCommandRepository>().GetByIdAsync(policy.Id, ct);
            Assert.NotNull(p);
            Assert.True(p.Update("fixture-policy-updated", now.AddMinutes(1), new SalesPolicyMutation()).IsSuccess);
            SalesOpportunity? o = await sp.GetRequiredService<ISalesOpportunityCommandRepository>().GetByIdAsync(opportunity.Id, ct);
            Assert.NotNull(o);
            Assert.True(o.Accept().IsSuccess);
            PersonalizedOffer? f = await sp.GetRequiredService<IPersonalizedOfferCommandRepository>().GetByIdAsync(offer.Id, ct);
            Assert.NotNull(f);
            Assert.True(f.Accept().IsSuccess);
            DailySalesBriefing? b = await sp.GetRequiredService<IDailySalesBriefingCommandRepository>().GetByIdAsync(briefing.Id, ct);
            Assert.NotNull(b);
            b.Publish();
            VisitSlot? v = await sp.GetRequiredService<IVisitSlotCommandRepository>().GetByIdAsync(visit.Id, ct);
            Assert.NotNull(v);
            Assert.True(v.Complete().IsSuccess);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
        }
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IServiceProvider sp = scope.ServiceProvider;
            Assert.Equal("fixture-policy-updated", (await sp.GetRequiredService<IGetSalesPolicyQueryRepository>().ReadAsync(new(policy.Id), ct))?.Name);
            Assert.Equal("Accepted", (await sp.GetRequiredService<IGetSalesOpportunityQueryRepository>().ReadAsync(new(opportunity.Id), ct))?.Status);
            Assert.Equal("Accepted", (await sp.GetRequiredService<IGetOfferQueryRepository>().ReadAsync(new(offer.Id), ct))?.Status);
            Assert.True((await sp.GetRequiredService<IGetBriefingQueryRepository>().ReadAsync(new(briefing.Id), ct))?.IsPublished);
            Assert.Equal("Completed", (await sp.GetRequiredService<IGetVisitQueryRepository>().ReadAsync(new(visit.Id, actor, customer, store), ct))?.Status);
            Assert.Null(await sp.GetRequiredService<IGetVisitQueryRepository>().ReadAsync(new(visit.Id, Guid.NewGuid(), customer, store), ct));
            Assert.Equal(offerEvent.Id, Assert.Single(await sp.GetRequiredService<IListOfferEventsQueryRepository>().ReadAsync(null, ct)).Id);
            Assert.Equal(decision.Id, Assert.Single(await sp.GetRequiredService<IListDecisionsQueryRepository>().ReadAsync(new(), ct)).Id);
            Assert.Equal(1, (await sp.GetRequiredService<IGetSalesRoiQueryRepository>().ReadAsync(new(), ct)).AcceptedOffers);
            Assert.Equal(12m, (await sp.GetRequiredService<IGetSalesRoiQueryRepository>().ReadAsync(new(), ct)).AcceptedAmount);

            foreach (string? term in new string?[] { null, "fixture" })
            {
                Assert.Single((await sp.GetRequiredService<IGetBriefingsQueryRepository>().ReadAsync(new(1, 10, actor), 1, 10, term, false, [], ct)).Rows);
                Assert.Single(await sp.GetRequiredService<ISearchBriefingsQueryRepository>().ReadAsync(term, null, 10, ct));
                Assert.Single((await sp.GetRequiredService<IListOffersQueryRepository>().ReadAsync(new(1, 10, customer, store, actor), 1, 10, term, term is not null, false, false, false, false, [customer], [], [], [], [], ct)).Rows);
                Assert.Single(await sp.GetRequiredService<ISearchOffersQueryRepository>().ReadAsync(term, null, 10, ct));
                Assert.Single((await sp.GetRequiredService<IGetSalesOpportunitiesQueryRepository>().ReadAsync(1, 10, term, false, false, false, false, [], [], [], [], ct)).Rows);
                Assert.Single(await sp.GetRequiredService<ISearchOpportunitiesQueryRepository>().ReadAsync(term, null, 10, ct));
                Assert.Single((await sp.GetRequiredService<IGetSalesPoliciesQueryRepository>().ReadAsync(1, 10, term ?? "", ct)).Rows);
                Assert.Single((await sp.GetRequiredService<IListVisitsQueryRepository>().ReadAsync(new(1, 10, actor, customer, store), 1, 10, term, term is not null, false, false, [actor], [], [], ct)).Rows);
            }
            Assert.Single(await sp.GetRequiredService<IListOpportunitiesQueryRepository>().ReadAsync(new(customer, store), ct));
            Assert.Single(await sp.GetRequiredService<IListPoliciesQueryRepository>().ReadAsync(new(true), ct));
        }

        SqlException denied = await Assert.ThrowsAsync<SqlException>(() => fixture.TryReadPrincipalWriteAsync(ct));
        Assert.Equal(229, denied.Number);

        await DeleteAsync<PersonalizedOfferEvent, IPersonalizedOfferEventCommandRepository>(provider, offerEvent.Id, ct);
        await DeleteAsync<SalesDecision, ISalesDecisionCommandRepository>(provider, decision.Id, ct);
        await DeleteAsync<VisitSlot, IVisitSlotCommandRepository>(provider, visit.Id, ct);
        await DeleteAsync<DailySalesBriefing, IDailySalesBriefingCommandRepository>(provider, briefing.Id, ct);
        await DeleteAsync<PersonalizedOffer, IPersonalizedOfferCommandRepository>(provider, offer.Id, ct);
        await DeleteAsync<SalesOpportunity, ISalesOpportunityCommandRepository>(provider, opportunity.Id, ct);
        await DeleteAsync<SalesPolicy, ISalesPolicyCommandRepository>(provider, policy.Id, ct);
    }

    [Fact(SkipUnless = nameof(HasSqlFixture), Skip = "Set SALESAI_TEST_SQL to an isolated loopback SQL Server master connection.")]
    public async Task Migration_is_idempotent_and_guarded_and_model_matches()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using SqlFixture fixture = await SqlFixture.CreateAsync(ct);
        await using (SalesAiDbContext context = fixture.CreateContext())
        {
            Assert.False(context.Database.HasPendingModelChanges());
        }
        await fixture.SeedRollbackEvidenceAsync(ct);
        SqlException rejected = await Assert.ThrowsAsync<SqlException>(() => fixture.RunScriptAsync(Current + "_rollback.sql", ct));
        Assert.Equal(51000, rejected.Number);
        await fixture.RemoveRollbackEvidenceAsync(ct);
        await fixture.RunScriptAsync(Current + "_rollback.sql", ct);
        await fixture.RunScriptAsync(Current + "_idempotent.sql", ct);
        await fixture.RunScriptAsync(Current + "_idempotent.sql", ct);
    }

    [Fact(SkipUnless = nameof(HasSqlFixture), Skip = "Set SALESAI_TEST_SQL to an isolated loopback SQL Server master connection.")]
    public async Task Real_http_crud_and_typed_public_api_keep_permission_scope_and_commit()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using SqlFixture fixture = await SqlFixture.CreateAsync(ct);
        var customer = Guid.NewGuid();
        var store = Guid.NewGuid();
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:ReadDatabase"] = fixture.ReadConnection,
            ["ConnectionStrings:WriteDatabase"] = fixture.WriteConnection
        });
        builder.Services.AddApplication([System.Reflection.Assembly.Load("OrderPro.Modules.SalesAi.Application")]);
        builder.Services.AddSalesAiModule(builder.Configuration);
        builder.Services.AddSingleton<IDateTimeProvider, FixtureClock>();
        builder.Services.AddSingleton<ICustomerDirectoryClient>(new FixtureCustomers(customer, store));
        var product = Guid.NewGuid();
        var catalog = new FixtureCatalog(product);
        builder.Services.AddSingleton<ICatalogProductClient>(catalog);
        builder.Services.AddSingleton<ICatalogQueryApi>(catalog);
        builder.Services.AddAuthentication("Fixture").AddScheme<AuthenticationSchemeOptions, FixtureAuthentication>("Fixture", null);
        builder.Services.AddAuthorization(options =>
        {
            foreach (string policy in FixturePolicies)
            {
                options.AddPolicy(policy, p => p.RequireClaim("permission", policy));
            }
        });
        await using WebApplication app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        ApiVersionSet versions = app.NewApiVersionSet().HasApiVersion(new ApiVersion(1)).Build();
        app.MapEndpoints(app.MapGroup("/v{version:apiVersion}").WithApiVersionSet(versions));
        // Fixture entry point calls the actual provider-owned facade, using the same scoped caller.
        app.MapGet("/fixture/policies", async (ISalesAiFieldSalesApi api, CancellationToken token) =>
        {
            Result<string> result = await api.ListPoliciesAsync(token);
            return result.IsSuccess ? Results.Content(result.Value, "application/json") : Results.StatusCode(403);
        });
        app.MapGet("/fixture/opportunities", async (Guid customerId, Guid storeId, ISalesAiFieldSalesApi api, CancellationToken token) =>
        {
            Result<string> result = await api.ListOpportunitiesAsync(customerId, storeId, token);
            return result.IsSuccess ? Results.Content(result.Value, "application/json") : Results.StatusCode(403);
        });
        app.MapPost("/fixture/opportunities", async (SalesAiOpportunityRequest request, ISalesAiFieldSalesApi api, CancellationToken token) =>
        {
            Result<string> result = await api.CreateOpportunityAsync(request, token);
            return result.IsSuccess ? Results.Content(result.Value, "application/json") : Results.StatusCode(403);
        });
        await app.StartAsync(ct);
        using HttpClient client = app.GetTestClient();
        using HttpResponseMessage anonymous = await client.GetAsync("/v1/sales-ai/policies", ct);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        client.DefaultRequestHeaders.Add("X-Sales-User", Guid.NewGuid().ToString());
        client.DefaultRequestHeaders.Add("X-Sales-Permission", "sales-ai:write");
        using HttpResponseMessage created = await client.PostAsJsonAsync("/v1/sales-ai/policies", new { name = "fixture-http", ruleJson = "{}" }, ct);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Guid id = (await created.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();
        Assert.Equal("fixture-http", await fixture.ScalarAsync("SELECT Name FROM [salesai].Policies WHERE Id = @id", id, ct));
        using HttpResponseMessage unauthorizedApi = await client.GetAsync("/fixture/policies", ct);
        Assert.Equal(HttpStatusCode.Forbidden, unauthorizedApi.StatusCode);
        client.DefaultRequestHeaders.Remove("X-Sales-Permission");
        client.DefaultRequestHeaders.Add("X-Sales-Permission", "sales-ai:visits:write");
        string legacy = await client.GetStringAsync("/v1/sales-ai/policies", ct);
        string typed = await client.GetStringAsync("/fixture/policies", ct);
        Assert.Equal(legacy, typed);
        using HttpResponseMessage unauthorizedStore = await client.GetAsync($"/fixture/opportunities?customerId={customer:D}&storeId={Guid.NewGuid():D}", ct);
        Assert.Equal(HttpStatusCode.Forbidden, unauthorizedStore.StatusCode);
        var request = new SalesAiOpportunityRequest(customer, null, "fixture-opportunity", 0.6m, store);
        using HttpResponseMessage newOpportunity = await client.PostAsJsonAsync("/fixture/opportunities", request, ct);
        Assert.Equal(HttpStatusCode.OK, newOpportunity.StatusCode);
        Guid opportunityId = (await newOpportunity.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();
        Assert.Equal("fixture-opportunity", await fixture.ScalarAsync("SELECT Title FROM [salesai].Opportunities WHERE Id = @id", opportunityId, ct));
        string query = $"?customerId={customer:D}&storeId={store:D}";
        Assert.Equal(await client.GetStringAsync("/v1/sales-ai/opportunities" + query, ct), await client.GetStringAsync("/fixture/opportunities" + query, ct));
        await DeleteAsync<SalesOpportunity, ISalesOpportunityCommandRepository>(app.Services, opportunityId, ct);

        // The incoming product-existence gate uses the real typed Catalog query contract.
        using HttpResponseMessage knownProduct = await client.PostAsJsonAsync("/fixture/opportunities",
            request with { ProductId = product, Title = "fixture-product" }, ct);
        Assert.Equal(HttpStatusCode.OK, knownProduct.StatusCode);
        Guid knownId = (await knownProduct.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();
        Assert.Equal(product, Assert.IsType<Guid>(await fixture.ScalarAsync("SELECT ProductId FROM [salesai].Opportunities WHERE Id = @id", knownId, ct)));
        var missingProduct = Guid.NewGuid();
        using HttpResponseMessage rejectedProduct = await client.PostAsJsonAsync("/fixture/opportunities",
            request with { ProductId = missingProduct }, ct);
        Assert.Equal(HttpStatusCode.Forbidden, rejectedProduct.StatusCode);
        Assert.Equal(0, await fixture.ScalarAsync("SELECT COUNT(*) FROM [salesai].Opportunities WHERE ProductId = @id", missingProduct, ct));
        await DeleteAsync<SalesOpportunity, ISalesOpportunityCommandRepository>(app.Services, knownId, ct);
        client.DefaultRequestHeaders.Remove("X-Sales-Permission");
        client.DefaultRequestHeaders.Add("X-Sales-Permission", "sales-ai:write");
        using HttpResponseMessage updated = await client.PutAsJsonAsync($"/v1/sales-ai/policies/{id:D}", new { name = "fixture-updated", ruleJson = "{}" }, ct);
        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        Assert.Equal("fixture-updated", await fixture.ScalarAsync("SELECT Name FROM [salesai].Policies WHERE Id = @id", id, ct));
        using HttpResponseMessage deleted = await client.DeleteAsync($"/v1/sales-ai/policies/{id:D}", ct);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(0, await fixture.ScalarAsync("SELECT COUNT(*) FROM [salesai].Policies WHERE Id = @id", id, ct));
    }

    [Fact(SkipUnless = nameof(HasSqlFixture), Skip = "Set SALESAI_TEST_SQL to an isolated loopback SQL Server master connection.")]
    public async Task Shared_transaction_rolls_back_staged_changes()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using SqlFixture fixture = await SqlFixture.CreateAsync(ct);
        using ServiceProvider provider = BuildServices(fixture);
        SalesPolicy policy = SalesPolicy.Create("rollback-fixture", "{}", DateTime.UtcNow).Value;
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IServiceProvider sp = scope.ServiceProvider;
            IUnitOfWork unit = sp.GetRequiredService<IUnitOfWork>();
            Result failure = await sp.GetRequiredService<ITransactionExecutor<IUnitOfWork>>().ExecuteAsync(unit, _ =>
            {
                sp.GetRequiredService<ISalesPolicyCommandRepository>().Add(policy);

                return Task.FromResult(Result.Failure(Error.Problem("Fixture.Rollback", "fixture")));
            }, TransactionIsolation.ReadCommitted, ct);
            Assert.True(failure.IsFailure);
        }
        Assert.Equal(0, await fixture.ScalarAsync("SELECT COUNT(*) FROM [salesai].Policies WHERE Id = @id", policy.Id, ct));
    }

    private sealed class FixtureClock : IDateTimeProvider
    {
        public DateTime Now => UtcNow;
        public DateTime UtcNow => new(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    }

    private sealed class FixtureCustomers(Guid customer, Guid store) : ICustomerDirectoryClient
    {
        public Task<bool> CanAccessStoreAsync(Guid customerId, Guid storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(customerId == customer && storeId == store);
        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
        public Task<IReadOnlyDictionary<Guid, string>> GetStoreNamesAsync(IReadOnlyList<Guid> storeIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
    }

    private sealed class FixtureCatalog(Guid product) : ICatalogProductClient, ICatalogQueryApi
    {
        public Task<IReadOnlySet<Guid>> FindExistingProductIdsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlySet<Guid>>(productIds.ToHashSet());
        public Task<IReadOnlyDictionary<Guid, string>> GetProductNamesAsync(IReadOnlyList<Guid> productIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
    
        Task<Result<IReadOnlySet<Guid>>> ICatalogProductClient.LookupExistingProductIdsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success<IReadOnlySet<Guid>>(productIds.Where(id => id == product).ToHashSet()));

        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>(productIds.Contains(product) ? [new(product, "Fixture product", "SKU", 1, 0, 1, 100m)] : []);

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(Guid productId, Guid customerId, Guid storeId, Guid userId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("The opportunity existence flow must not query promotional rules.");
    }

    private sealed class FixtureAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Sales-User", out Microsoft.Extensions.Primitives.StringValues user))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }
            var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.ToString()), new Claim("sub", user.ToString())], Scheme.Name);
            if (Request.Headers.TryGetValue("X-Sales-Permission", out Microsoft.Extensions.Primitives.StringValues permission))
            {
                identity.AddClaim(new Claim("permission", permission.ToString()));
            }
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    private static ServiceProvider BuildServices(SqlFixture fixture)
    {
        using var configuration = new ConfigurationManager();
        configuration["ConnectionStrings:ReadDatabase"] = fixture.ReadConnection;
        configuration["ConnectionStrings:WriteDatabase"] = fixture.WriteConnection;
        IServiceCollection services = new ServiceCollection().AddLogging();
        services.AddSalesAiModule(configuration);
        return services.BuildServiceProvider();
    }

    private static async Task DeleteAsync<TEntity,TRepository>(IServiceProvider provider, Guid id, CancellationToken ct)
        where TEntity : Entity<Guid>
        where TRepository : class, IGenericCommandRepository<TEntity, Guid>
    {
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            TRepository repository = scope.ServiceProvider.GetRequiredService<TRepository>();
            TEntity? entity = await repository.GetByIdAsync(id, ct);
            Assert.NotNull(entity);
            repository.Delete(entity);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
        }
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            Assert.Null(await scope.ServiceProvider.GetRequiredService<TRepository>().GetByIdAsync(id, ct));
        }
    }

    private sealed class SqlFixture(string masterConnection) : IAsyncDisposable
    {
        private readonly string _database = "SalesAiTest_" + Guid.NewGuid().ToString("N");
        private readonly string _readLogin = "SalesAiReader_" + Guid.NewGuid().ToString("N");
        private readonly string _readPassword = "MiFixtureAa!" + Guid.NewGuid().ToString("N");

        public string WriteConnection => new SqlConnectionStringBuilder(masterConnection) { InitialCatalog = _database }.ConnectionString;
        public string ReadConnection => new SqlConnectionStringBuilder(WriteConnection) { UserID = _readLogin, Password = _readPassword }.ConnectionString;

        [SuppressMessage("Reliability", "CA2000", Justification = "The guarded finally disposes a failed fixture; successful construction transfers ownership to the await using caller.")]
        public static async Task<SqlFixture> CreateAsync(CancellationToken ct)
        {
            var settings = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("SALESAI_TEST_SQL")) { Pooling = false };
            Assert.Equal("master", settings.InitialCatalog);
            Assert.Matches("^127[.]0[.]0[.]1,[0-9]+$", settings.DataSource);
            SqlFixture? fixture = null;
            try
            {
                fixture = new(settings.ConnectionString);
                await using SalesAiDbContext context = fixture.CreateContext();
                await context.GetService<IMigrator>().MigrateAsync(Previous, ct);
                await fixture.RunScriptAsync(Current + "_idempotent.sql", ct);
                await fixture.RunScriptAsync(Current + "_idempotent.sql", ct);
                await ExecuteAsync(settings.ConnectionString, $"CREATE LOGIN [{fixture._readLogin}] WITH PASSWORD = '{fixture._readPassword}'", ct);
                await ExecuteAsync(fixture.WriteConnection,
                    $"CREATE USER [{fixture._readLogin}] FOR LOGIN [{fixture._readLogin}]; GRANT SELECT ON SCHEMA::[salesai] TO [{fixture._readLogin}];", ct);
                SqlFixture ready = fixture;
                fixture = null;
                return ready;
            }
            finally
            {
                if (fixture is not null)
                {
                    await fixture.DisposeAsync();
                }
            }
        }

        public Task TryReadPrincipalWriteAsync(CancellationToken ct) => ExecuteAsync(ReadConnection,
            "UPDATE [salesai].[Policies] SET Name = N'forbidden';", ct);

        public Task SeedRollbackEvidenceAsync(CancellationToken ct) => ExecuteAsync(WriteConnection,
            "INSERT INTO [salesai].[InboxMessages] (Id, Type, Content) VALUES (NEWID(), N'fixture', N'{}');", ct);

        public Task RemoveRollbackEvidenceAsync(CancellationToken ct) => ExecuteAsync(WriteConnection,
            "DELETE FROM [salesai].[InboxMessages] WHERE Type = N'fixture';", ct);

        public SalesAiDbContext CreateContext() => new(new DbContextOptionsBuilder<SalesAiDbContext>()
            .UseSqlServer(WriteConnection, options => options.MigrationsHistoryTable("__EFMigrationsHistory", "salesai")).Options);

        [SuppressMessage("Security", "CA2100", Justification = "All fixture statements are fixed source literals. The optional row identifier is bound as a parameter.")]
        public async Task<object?> ScalarAsync(string sql, Guid? id, CancellationToken ct)
        {
            await using var connection = new SqlConnection(ReadConnection);
            await connection.OpenAsync(ct);
            await using SqlCommand command = connection.CreateCommand();
            command.CommandText = sql;
            if (id.HasValue)
            {
                command.Parameters.AddWithValue("@id", id.Value);
            }
            return await command.ExecuteScalarAsync(ct);
        }

        [SuppressMessage("Security", "CA2100", Justification = "Statements are checked-in migration scripts executed only on a named disposable fixture database.")]
        public async Task RunScriptAsync(string name, CancellationToken ct)
        {
            DirectoryInfo? root = new(AppContext.BaseDirectory);
            while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx")))
            {
                root = root.Parent;
            }
            Assert.NotNull(root);
            string script = await File.ReadAllTextAsync(Path.Combine(root.FullName, "scripts", "migrations", "SalesAi", name), ct);
            await using var connection = new SqlConnection(WriteConnection);
            await connection.OpenAsync(ct);
            foreach (string batch in Regex.Split(script, "^GO\\s*$", RegexOptions.Multiline, TimeSpan.FromSeconds(1)))
            {
                if (string.IsNullOrWhiteSpace(batch))
                {
                    continue;
                }
                await using SqlCommand command = connection.CreateCommand();
                command.CommandText = batch;
                await command.ExecuteNonQueryAsync(ct);
            }
        }

        public async ValueTask DisposeAsync() => await ExecuteAsync(masterConnection,
            $"IF DB_ID(N'{_database}') IS NOT NULL BEGIN ALTER DATABASE [{_database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_database}]; END; " +
            $"IF SUSER_ID(N'{_readLogin}') IS NOT NULL DROP LOGIN [{_readLogin}];", CancellationToken.None);

        [SuppressMessage("Security", "CA2100", Justification = "Fixture DDL uses only generated identifiers and a generated disposable login password.")]
        private static async Task ExecuteAsync(string connectionString, string sql, CancellationToken ct)
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync(ct);
            await using SqlCommand command = connection.CreateCommand();
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync(ct);
        }
    }
}
