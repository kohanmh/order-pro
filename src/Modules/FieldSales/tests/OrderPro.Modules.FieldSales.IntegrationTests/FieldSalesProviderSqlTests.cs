using OrderPro.Modules.FieldSales.Application.Visits.Commands.AdminPlan;
using OrderPro.Modules.FieldSales.Application.Visits.Commands.GenerateDaily;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using OrderPro.Modules.FieldSales.Application.Abstractions.Customers;
using Dapper;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedule;
using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedules;
using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.Persistence;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.GetRouteStore;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.GetRouteStores;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.Persistence;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Commands.Create;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Commands.Update;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Queries;
using OrderPro.Modules.FieldSales.Application.SalesLines.Queries.Persistence;
using OrderPro.Modules.FieldSales.Application.SalesLines.Queries.SearchSalesLines;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoute;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.Persistence;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.SearchSalesRoutes;
using OrderPro.Modules.FieldSales.Application.Schedules.Commands;
using OrderPro.Modules.FieldSales.Application.Schedules.Queries.Persistence;
using OrderPro.Modules.FieldSales.Application.ScheduleExceptions.Queries.GetSchedule;
using OrderPro.Modules.FieldSales.Application.SalesLineProducts.Moldes;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.Verification.Queries.Persistence;
using OrderPro.Modules.FieldSales.Application.Verification.Queries.SearchVerificationPolicies;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetLiveLocations;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetLocationHistory;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.SearchVisitors;
using OrderPro.Modules.FieldSales.Application.Visits.Commands.Plan;
using OrderPro.Modules.FieldSales.Application.Visits.Commands.SubmitAssistedOrder;
using OrderPro.Modules.FieldSales.Application.Visits.Commands.Complete;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetAdminVisits;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitActivities;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisit;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisits;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.Persistence;
using OrderPro.Modules.FieldSales.Bootstrapper;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using OrderPro.Modules.FieldSales.Infrastructure.Database;
using OrderPro.Modules.FieldSales.PublicApi;

namespace OrderPro.Modules.FieldSales.IntegrationTests;

public sealed class FieldSalesProviderSqlTests
{
    [Fact]
    public async Task Real_owned_mutations_and_every_typed_read_use_disposable_sql_database()
    {
        string? source = Environment.GetEnvironmentVariable("ORDERPRO_FIELDSALES_TEST_SQLSERVER");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(source), "Requires isolated SQL Server.");
        var writer = new SqlConnectionStringBuilder(source) { InitialCatalog = $"OrderPro_FieldSales_{Guid.NewGuid():N}", Pooling = false };
        Assert.StartsWith("127.0.0.1,", writer.DataSource, StringComparison.Ordinal);
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using FieldSalesSqlReadPrincipal principal = new(source, writer.InitialCatalog);
        await principal.CreateAsync(ct);
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = writer.ConnectionString,
            ["ConnectionStrings:ReadDatabase"] = principal.ConnectionString
        };
        var clock = new FixtureClock();
        IServiceCollection registration = new ServiceCollection().AddLogging();
        registration.AddApplication([FieldSalesModule.ApplicationAssembly]);
        registration.AddFieldSalesModule(configuration);
        registration.AddSingleton<IDateTimeProvider>(clock);
        registration.AddSingleton<IDateTimeZoneConverter, FixtureTimeZone>();
        registration.AddSingleton<ICustomerStoreDirectory, FixtureStoreDirectory>();
        registration.AddAuthorization(options => options.AddPolicy("visitor-app:access",
            policy => policy.RequireAuthenticatedUser().RequireClaim("permission", "visitor-app:access")));
        await using ServiceProvider provider = registration.BuildServiceProvider();
        DateTime now = clock.UtcNow;
        var day = DateOnly.FromDateTime(now);
        var actor = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        var customer = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var product = Guid.NewGuid();
        try
        {
            await using (AsyncServiceScope initial = provider.CreateAsyncScope())
            {
                FieldSalesDbContext context = initial.ServiceProvider.GetRequiredService<FieldSalesDbContext>();
                await context.Database.MigrateAsync(ct);
                Assert.False(context.Database.HasPendingModelChanges());
                await principal.GrantAsync(ct);
            }

            Result<SalesLineResponse> line = await Send(provider, new CreateSalesLineCommand("Fixture line", "FIXLINE", branch, null, true), ct);
            Assert.True(line.IsSuccess, line.Error.ToString());
            Guid lineId = line.Value.Id;
            SalesRoute route = SalesRoute.Create("Fixture route", "FIXROUTE", now).Value;
            VisitVerificationPolicy policy = VisitVerificationPolicy.Create("Fixture policy", true, 100, false, false,
                VerificationMode.Any, true, true, now).Value;
            Assert.True(route.Configure("Fixture route", "FIXROUTE", null, lineId, policy.Id, true).IsSuccess);
            VisitorProfile visitor = VisitorProfile.Create(actor, "FIXVISITOR", null, lineId, branch, now).Value;
            RouteStore store = RouteStore.Create(route.Id, storeId, 1).Value;
            Assert.True(store.ConfigureTrustedStore(customer, 35.7m, 51.4m, "FIXTAG", "FIXQR").IsSuccess);
            RouteSchedule schedule = RouteSchedule.Create(route.Id, visitor.Id, ((int)day.DayOfWeek + 1) % 7, 1, 0,
                true, day, null).Value;
            ScheduleException exception = ScheduleException.Create(day.AddDays(1), route.Id, visitor.Id,
                ScheduleExceptionAction.Skip, null, "fixture", now).Value;
            VisitorLocation location = VisitorLocation.Create(visitor.Id, 35.7m, 51.4m, 2, null, null, null, now, now).Value;
            await using (AsyncServiceScope setup = provider.CreateAsyncScope())
            {
                IServiceProvider services = setup.ServiceProvider;
                services.GetRequiredService<IVisitVerificationPolicyCommandRepository>().Add(policy);
                services.GetRequiredService<ISalesRouteCommandRepository>().Add(route);
                services.GetRequiredService<IVisitorProfileCommandRepository>().Add(visitor);
                services.GetRequiredService<IRouteStoreCommandRepository>().Add(store);
                services.GetRequiredService<IRouteScheduleCommandRepository>().Add(schedule);
                services.GetRequiredService<IScheduleExceptionCommandRepository>().Add(exception);
                services.GetRequiredService<IVisitorLocationCommandRepository>().Add(location);
                services.GetRequiredService<ISalesLineCommandRepository>().InsertProduct(SalesLineProduct.Create(lineId, product));
                await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
            }

            // Independently read the inserted line, update using the genuine row version, then read the result.
            Result<SalesLineResponse> changed = await Send(provider, new UpdateSalesLineCommand(lineId, "Fixture line updated", "FIXLINE",
                branch, null, true, line.Value.RowVersion), ct);
            Assert.True(changed.IsSuccess, changed.Error.ToString());
            // Offline operation key is the existing business row, not a second technical receipt.
            var plan = new PlanVisitCommand(actor, route.Id, storeId, customer, day.ToDateTime(TimeOnly.MinValue), 1, "fixture-plan");
            Result<FieldSalesResourceResponse> created = await Send(provider, plan, ct);
            Assert.True(created.IsSuccess, created.Error.ToString());
            Guid visitId = created.Value.Id;
            Result<FieldSalesResourceResponse> replay = await Send(provider, plan, ct);
            Assert.True(replay.IsSuccess);
            Assert.True(replay.Value.IsReplay);
            Assert.Equal(visitId, replay.Value.Id);
            Assert.True((await Send(provider, plan with { CustomerId = Guid.NewGuid() }, ct)).IsFailure);
            var order = new SubmitAssistedOrderCommand(actor, visitId, "fixture-order");
            Result<FieldSalesResourceResponse> ordered = await Send(provider, order, ct);
            Assert.True(ordered.IsSuccess, ordered.Error.ToString());
            Result<FieldSalesResourceResponse> orderReplay = await Send(provider, order, ct);
            Assert.True(orderReplay.IsSuccess);
            Assert.True(orderReplay.Value.IsReplay);
            Assert.Equal(ordered.Value.Id, orderReplay.Value.Id);

            await using (AsyncServiceScope read = provider.CreateAsyncScope())
            {
                IServiceProvider services = read.ServiceProvider;
                IRouteScheduleQueryRepository routeSchedules = services.GetRequiredService<IRouteScheduleQueryRepository>();
                Assert.Equal(schedule.Id, (await routeSchedules.GetRouteScheduleAsync(new GetRouteScheduleQuery(schedule.Id), ct))!.Id);
                Assert.Equal(schedule.Id, Assert.Single(await routeSchedules.GetRouteSchedulesAsync(new GetRouteSchedulesQuery(day, day), null, false, [], ct)).Id);
                IRouteStoreQueryRepository stores = services.GetRequiredService<IRouteStoreQueryRepository>();
                Assert.Equal(store.Id, (await stores.GetRouteStoreAsync(new GetRouteStoreQuery(store.Id, ""), ct))!.Id);
                Assert.Equal(store.Id, Assert.Single(await stores.GetRouteStoresAsync(new GetRouteStoresQuery(route.Id, ""), ct)).Id);
                ISalesLineQueryRepository lines = services.GetRequiredService<ISalesLineQueryRepository>();
                Assert.Equal(product, Assert.Single(await lines.GetSalesLineProductsAsync(new GetSalesLineProductsQuery(lineId, null, ""), ct)).ProductId);
                Assert.Equal("Fixture line updated", Assert.Single((await lines.GetSalesLinesAsync(1, 10, "FIXLINE", [], null, null, ct)).Rows).Name);
                Assert.Equal(product, Assert.Single(await lines.GetSalesLineScopeAsync(lineId, ct)));
                Assert.Equal(branch, (await lines.FindLineAsync(lineId, ct))!.VendorBranchId);
                OrderPro.Modules.FieldSales.Application.SalesLines.Queries.SearchSalesLines.SalesLineRow searchLine = Assert.Single(await lines.SearchSalesLinesAsync(new SearchSalesLinesQuery("FIXLINE", true, 10, null), "FIXLINE", null, 10, ct));
                Assert.Equal(lineId, searchLine.Id);
                Assert.Empty(await lines.SearchSalesLinesAsync(new SearchSalesLinesQuery("FIXLINE", false, 10, "cursor"), "FIXLINE", new SalesLineSearchCursor(searchLine.CreatedAtUtc, searchLine.Id), 10, ct));
                ISalesRouteQueryRepository routes = services.GetRequiredService<ISalesRouteQueryRepository>();
                Assert.Equal(route.Id, (await routes.GetSalesRouteAsync(new GetSalesRouteQuery(route.Id), ct))!.Id);
                Assert.Equal(route.Id, Assert.Single((await routes.GetSalesRoutesAsync(1, 10, "FIXROUTE", null, null, null, ct)).Rows).Id);
                Assert.Equal(route.Id, Assert.Single(await routes.GetVisitorSalesRoutesAsync(visitor.Id, null, ct)).Id);
                OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.SearchSalesRoutes.RouteRow searchRoute = Assert.Single(await routes.SearchSalesRoutesAsync(new SearchSalesRoutesQuery("FIXROUTE", true, 10, null), "FIXROUTE", null, 10, ct));
                Assert.Equal(route.Id, searchRoute.Id);
                Assert.Empty(await routes.SearchSalesRoutesAsync(new SearchSalesRoutesQuery("FIXROUTE", false, 10, "cursor"), "FIXROUTE", new SalesRouteSearchCursor(searchRoute.CreatedAtUtc, searchRoute.Id), 10, ct));
                IScheduleQueryRepository rules = services.GetRequiredService<IScheduleQueryRepository>();
                Assert.Equal(exception.Id, Assert.Single(await rules.GetScheduleExceptionsAsync(new GetScheduleExceptionsQuery(day.AddDays(1)), ct)).Id);
                IVerificationPolicyQueryRepository policies = services.GetRequiredService<IVerificationPolicyQueryRepository>();
                Assert.Equal(policy.Id, Assert.Single(await policies.GetVerificationPoliciesAsync("Fixture", null, null, ct)).Id);
                OrderPro.Modules.FieldSales.Application.Verification.Queries.SearchVerificationPolicies.PolicyRow searchPolicy = Assert.Single(await policies.SearchVerificationPoliciesAsync(new SearchVerificationPoliciesQuery("Fixture", true, 10, null), "Fixture", null, 10, ct));
                Assert.Equal(policy.Id, searchPolicy.Id);
                Assert.Empty(await policies.SearchVerificationPoliciesAsync(new SearchVerificationPoliciesQuery("Fixture", false, 10, "cursor"), "Fixture", new VerificationPolicySearchCursor(searchPolicy.CreatedAtUtc, searchPolicy.Id), 10, ct));
                IVisitorLocationQueryRepository locations = services.GetRequiredService<IVisitorLocationQueryRepository>();
                Assert.Equal(visitor.Id, Assert.Single(await locations.GetLiveVisitorLocationsAsync(new GetLiveVisitorLocationsQuery(), now.AddMinutes(-2), ct)).VisitorId);
                var history = new GetVisitorLocationHistoryQuery(visitor.Id, now.AddMinutes(-1), now.AddMinutes(1));
                Assert.Equal(1, await locations.GetVisitorLocationHistoryOwnerAsync(history, ct));
                Assert.Equal(location.Latitude, Assert.Single(await locations.GetVisitorLocationHistoryRowsAsync(history, history.FromUtc, history.ToUtc, ct)).Latitude);
                IVisitorQueryRepository visitors = services.GetRequiredService<IVisitorQueryRepository>();
                Assert.Equal(customer, Assert.Single(await visitors.GetVisitorAccessScopeAsync(visitor.Id, ct)).CustomerId);
                Assert.Equal(visitor.Id, (await visitors.GetVisitorProfileAsync(visitor.Id, ct))!.Id);
                Assert.Equal(visitor.Id, Assert.Single((await visitors.GetVisitorProfilesAsync(1, 10, null, true, [actor], [], null, null, ct)).Rows).Id);
                OrderPro.Modules.FieldSales.Application.Visitors.Queries.SearchVisitors.VisitorRow searchVisitor = Assert.Single(await visitors.SearchVisitorsAsync(new SearchVisitorsQuery("FIXVISITOR", true, 10, null), "FIXVISITOR", null, 10, ct));
                Assert.Equal(visitor.Id, searchVisitor.Id);
                Assert.Empty(await visitors.SearchVisitorsAsync(new SearchVisitorsQuery("FIXVISITOR", false, 10, "cursor"), "FIXVISITOR", new VisitorSearchCursor(searchVisitor.CreatedAtUtc, searchVisitor.Id), 10, ct));
                Assert.Equal(visitor.Id, (await visitors.FindSubjectAsync(actor, true, ct))!.Id);
                Assert.Null(await visitors.FindSubjectAsync(Guid.NewGuid(), true, ct));
                IVisitQueryRepository visits = services.GetRequiredService<IVisitQueryRepository>();
                Assert.Equal(visitId, Assert.Single((await visits.GetAdminVisitsAsync(new GetAdminVisitsQuery(day, null, visitor.Id, route.Id, 1, 10), 1, 10, null,
                    false, [], false, [], false, [], ct)).Rows).Id);
                Assert.Equal(actor, await visits.GetVisitActivitiesOwnerAsync(new GetVisitActivitiesQuery(visitId), ct));
                Assert.Single(await visits.GetVisitActivitiesRowsAsync(new GetVisitActivitiesQuery(visitId), actor, ct));
                Assert.NotNull(await visits.GetVisitorVisitAsync(new GetVisitorVisitQuery(actor, visitId), visitor.Id, ct));
                Assert.Null(await visits.GetVisitorVisitAsync(new GetVisitorVisitQuery(actor, visitId), Guid.NewGuid(), ct));
                Assert.Equal(visitId, Assert.Single(await visits.GetVisitorVisitsAsync(new GetVisitorVisitsQuery(actor, day), visitor.Id, ct)).Id);
                RouteVisitResponse sync = Assert.Single(await visits.GetVisitSyncAsync(visitor.Id, null, Guid.Empty, 10, ct));
                Assert.Equal(visitId, sync.Id);
                Assert.Empty(await visits.GetVisitSyncAsync(visitor.Id, sync.UpdatedAtUtc, sync.Id, 10, ct));
                Assert.Equal(visitId, Assert.Single(await visits.GetWeeklyPlansAsync(visitor.Id, day, day, ct)).Id);
                FieldSalesVisitorScopeLookup scope = await services.GetRequiredService<IFieldSalesApi>().GetVisitorSalesScopeAsync(actor, ct);
                Assert.Equal(FieldSalesVisitorScopeStatus.Available, scope.Status);
                Assert.Contains(product, scope.Scope!.ProductIds);
            }

            // Provider-owned actor authorization, actual weekly read and actual Complete handler.
            await using (AsyncServiceScope facadeScope = provider.CreateAsyncScope())
            {
                IServiceProvider services = facadeScope.ServiceProvider;
                IHttpContextAccessor accessor = services.GetRequiredService<IHttpContextAccessor>();
                IFieldSalesVisitApi facade = services.GetRequiredService<IFieldSalesVisitApi>();
                var http = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", actor.ToString())], "fixture"))
                };
                http.Request.Headers.Authorization = "Bearer fixture-token";
                accessor.HttpContext = http;
                try
                {
                    Assert.True((await facade.GetWeeklyPlansAsync(actor, ct)).IsFailure);
                    ((ClaimsIdentity)http.User.Identity!).AddClaim(new Claim("permission", "visitor-app:access"));
                    Assert.True((await facade.GetWeeklyPlansAsync(Guid.NewGuid(), ct)).IsFailure);
                    Result<FieldSalesWeeklyPlan> weekly = await facade.GetWeeklyPlansAsync(actor, ct);
                    Assert.True(weekly.IsSuccess, weekly.Error.ToString());
                    Assert.Equal(visitId, Assert.Single(weekly.Value.Visits).Id);
                    Assert.Equal("Fixture Store", weekly.Value.Visits[0].StoreName);
                    Result<FieldSalesVisitCompletion> complete = await facade.CompleteVisitAsync(actor, visitId, "ordered", null, ordered.Value.Id, ct);
                    Assert.True(complete.IsSuccess, complete.Error.ToString());
                    Assert.False(complete.Value.IsReplay);
                    Result<FieldSalesVisitCompletion> completeReplay = await facade.CompleteVisitAsync(actor, visitId, "ordered", null, ordered.Value.Id, ct);
                    Assert.True(completeReplay.IsSuccess);
                    Assert.True(completeReplay.Value.IsReplay);
                    Assert.True((await facade.CompleteVisitAsync(actor, visitId, "closed", null, null, ct)).IsFailure);
                }
                finally
                {
                    accessor.HttpContext = null;
                }
            }

            // Concurrent offline replay in separate request scopes returns one persisted identity.
            foreach (int count in new[] { 2, 5, 10 })
            {
                Result<FieldSalesResourceResponse>[] replays = await Task.WhenAll(Enumerable.Range(0, count)
                    .Select(_ => Send(provider, plan, ct)));
                Assert.All(replays, result =>
                {
                    Assert.True(result.IsSuccess);
                    Assert.True(result.Value.IsReplay);
                    Assert.Equal(visitId, result.Value.Id);
                });
            }

            // Competing fresh same-key requests use separate serializable scopes.
            // Legacy SQL lock conflicts are recoverable by replay; never add a second business effect.
            foreach (int count in new[] { 2, 5, 10 })
            {
                PlanVisitCommand race = plan with
                {
                    VisitDate = day.AddDays(count + 3).ToDateTime(TimeOnly.MinValue),
                    ClientOperationId = $"race-{count}"
                };
                await Task.WhenAll(Enumerable.Range(0, count).Select(async _ =>
                {
                    try
                    {
                        Result<FieldSalesResourceResponse> attempt = await Send(provider, race, ct);
                        if (attempt.IsFailure)
                        {
                            Assert.True(attempt.Error == FieldSalesErrors.IdempotencyConflict
                                || attempt.Error == FieldSalesErrors.ConcurrencyConflict, attempt.Error.ToString());
                        }
                    }
                    catch (Exception ex) when (OrderPro.BuildingBlocks.Infrastructure.Data.PersistenceExceptionClassifier.Classify(ex).ProviderErrorNumber == 1205)
                    {
                        // The legacy serializable key check can lose a deadlock race.
                        // A subsequent independent retry must resolve the already committed business record.
                    }
                }));
                Result<FieldSalesResourceResponse> resolved = await Send(provider, race, ct);
                Assert.True(resolved.IsSuccess, resolved.Error.ToString());
                Assert.True(resolved.Value.IsReplay);
                await using var verify = new SqlConnection(principal.ConnectionString);
                Assert.Equal(1, await verify.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM [fieldsales].[RouteVisits] WHERE ClientOperationId = @ClientOperationId;",
                    new { race.ClientOperationId }, cancellationToken: ct)));
            }
            // A physically deleted visit's native key can be reused. No extra permanent technical receipt is introduced.
            PlanVisitCommand reusable = plan with { VisitDate = day.AddDays(2).ToDateTime(TimeOnly.MinValue), ClientOperationId = "fixture-reuse" };
            Result<FieldSalesResourceResponse> first = await Send(provider, reusable, ct);
            Assert.True(first.IsSuccess, first.Error.ToString());
            Assert.True((await Send(provider, new DeleteScheduleCommand(first.Value.Id, DeleteScheduleKind.Visit), ct)).IsSuccess);
            Result<FieldSalesResourceResponse> reused = await Send(provider, reusable, ct);
            Assert.True(reused.IsSuccess, reused.Error.ToString());
            Assert.False(reused.Value.IsReplay);
            Assert.NotEqual(first.Value.Id, reused.Value.Id);
            // Server-generated admin keys and daily planning keep the original business-record replay policy.
            var adminPlan = new AdminPlanVisitCommand(visitor.Id, route.Id, storeId, day.AddDays(15));
            Result<FieldSalesResourceResponse> adminCreated = await Send(provider, adminPlan, ct);
            Assert.True(adminCreated.IsSuccess, adminCreated.Error.ToString());
            Result<FieldSalesResourceResponse> adminReplay = await Send(provider, adminPlan, ct);
            Assert.True(adminReplay.IsSuccess);
            Assert.True(adminReplay.Value.IsReplay);
            Assert.Equal(adminCreated.Value.Id, adminReplay.Value.Id);

            var generate = new GenerateDailyVisitsCommand(day.AddDays(14), 1);
            Result<GenerateDailyVisitsResponse> generated = await Send(provider, generate, ct);
            Assert.True(generated.IsSuccess, generated.Error.ToString());
            Assert.Equal(1, generated.Value.Created);
            Result<GenerateDailyVisitsResponse> regenerated = await Send(provider, generate, ct);
            Assert.True(regenerated.IsSuccess);
            Assert.Equal(0, regenerated.Value.Created);
            Assert.Equal(1, regenerated.Value.Existing);
            // Equal datetime2(7) values across multiple visits: the GUID tie-breaker must neither
            // duplicate nor drop rows when carrying the persisted timestamp into the next page.
            await using (AsyncServiceScope cursorRead = provider.CreateAsyncScope())
            {
                IVisitQueryRepository repository = cursorRead.ServiceProvider.GetRequiredService<IVisitQueryRepository>();
                List<RouteVisitResponse> all = await repository.GetVisitorVisitsAsync(new GetVisitorVisitsQuery(actor, null), visitor.Id, ct);
                var seen = new HashSet<Guid>();
                DateTime? after = null;
                Guid afterId = Guid.Empty;
                for (int page = 0; page <= all.Count; page++)
                {
                    List<RouteVisitResponse> rows = await repository.GetVisitSyncAsync(visitor.Id, after, afterId, 1, ct);
                    if (rows.Count == 0)
                    {
                        break;
                    }
                    RouteVisitResponse row = Assert.Single(rows);
                    Assert.True(seen.Add(row.Id));
                    after = row.UpdatedAtUtc;
                    afterId = row.Id;
                }
                Assert.Equal(all.Count, seen.Count);
                Assert.All(all, row => Assert.Contains(row.Id, seen));
            }
            await using (var readOnly = new SqlConnection(principal.ConnectionString))
            {
                SqlException denied = await Assert.ThrowsAsync<SqlException>(() => readOnly.ExecuteAsync(
                    new CommandDefinition("UPDATE [fieldsales].[SalesLines] SET IsActive = 0;", cancellationToken: ct)));
                Assert.Equal(229, denied.Number);
            }
            // Rollback a staged row; verify independently and then retry successfully.
            Guid rejectedId;
            await using (AsyncServiceScope rollback = provider.CreateAsyncScope())
            {
                IServiceProvider services = rollback.ServiceProvider;
                SalesLine staged = SalesLine.Create("Rollback line", "ROLLBACK", branch, now).Value;
                rejectedId = staged.Id;
                Result result = await services.GetRequiredService<IFieldSalesTransactionExecutor>().ExecuteSerializableAsync(inner =>
                {
                    services.GetRequiredService<ISalesLineCommandRepository>().Add(staged);
                    return Task.FromResult(Result.Failure(FieldSalesErrors.IdempotencyConflict));
                }, FieldSalesErrors.ConcurrencyConflict, FieldSalesErrors.IdempotencyConflict, ct);
                Assert.True(result.IsFailure);
            }
            await using (var independent = new SqlConnection(principal.ConnectionString))
            {
                Assert.Equal(0, await independent.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM [fieldsales].[SalesLines] WHERE Id = @Id;", new { Id = rejectedId }, cancellationToken: ct)));
                Assert.Equal(1, await independent.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM [fieldsales].[AssistedOrders] WHERE ClientOperationId = N'fixture-order';", cancellationToken: ct)));
            }

            // Force a real SQL foreign-key rejection after staging two rows; neither may survive the transaction.
            Guid failedId;
            await using (AsyncServiceScope failed = provider.CreateAsyncScope())
            {
                IServiceProvider services = failed.ServiceProvider;
                ISalesLineCommandRepository command = services.GetRequiredService<ISalesLineCommandRepository>();
                SalesLine staged = SalesLine.Create("Atomic row", "ATOMIC", branch, now).Value;
                failedId = staged.Id;
                Result result = await services.GetRequiredService<IFieldSalesTransactionExecutor>().ExecuteSerializableAsync(inner =>
                {
                    command.Add(staged);
                    command.InsertProduct(SalesLineProduct.Create(Guid.NewGuid(), Guid.NewGuid()));
                    return Task.FromResult(Result.Success());
                }, FieldSalesErrors.ConcurrencyConflict, FieldSalesErrors.IdempotencyConflict, ct);
                Assert.True(result.IsFailure);
            }
            await using (var independent = new SqlConnection(principal.ConnectionString))
            {
                Assert.Equal(0, await independent.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM [fieldsales].[SalesLines] WHERE Id = @Id;", new { Id = failedId }, cancellationToken: ct)));
            }
            Assert.True((await Send(provider, new CreateSalesLineCommand("Atomic retry", "ATOMIC", branch, null, true), ct)).IsSuccess);
            // Existing delete endpoint, not a newly invented business operation.
            Assert.True((await Send(provider, new DeleteScheduleCommand(exception.Id, DeleteScheduleKind.Exception), ct)).IsSuccess);
            await using (var independent = new SqlConnection(principal.ConnectionString))
            {
                Assert.Equal(0, await independent.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM [fieldsales].[ScheduleExceptions] WHERE Id = @Id;", new { exception.Id }, cancellationToken: ct)));
                Assert.Equal(0, await independent.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM [fieldsales].[IdempotencyRecords];", cancellationToken: ct)));
            }
        }
        finally
        {
            await using AsyncServiceScope cleanup = provider.CreateAsyncScope();
            await cleanup.ServiceProvider.GetRequiredService<FieldSalesDbContext>().Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

    private static async Task<TResponse> Send<TResponse>(ServiceProvider provider, IRequest<TResponse> request, CancellationToken ct)
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, ct);
    }

    private sealed class FixtureTimeZone : IDateTimeZoneConverter
    {
        public DateTime ToLocal(DateTime utcDateTime) => utcDateTime.AddHours(3.5);
        public DateTime ToUtc(DateTime localDateTime) => localDateTime.AddHours(-3.5);
    }

    private sealed class FixtureStoreDirectory : ICustomerStoreDirectory
    {
        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(IReadOnlyList<Guid> customerIds,
            string accessToken, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(customerIds.ToDictionary(id => id, _ => "Fixture Customer"));

        public Task<IReadOnlyDictionary<Guid, string>> GetStoreNamesAsync(IReadOnlyList<Guid> storeIds,
            string accessToken, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(storeIds.ToDictionary(id => id, _ => "Fixture Store"));
    }
    private sealed class FixtureClock : IDateTimeProvider
    {
        public DateTime UtcNow { get; } = new DateTime(2026, 12, 31, 10, 0, 0, DateTimeKind.Utc).AddTicks(1234);
        public DateTime Now => UtcNow;
    }
}
