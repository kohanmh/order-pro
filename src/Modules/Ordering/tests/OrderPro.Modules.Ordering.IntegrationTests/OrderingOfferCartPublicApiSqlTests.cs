using System.Security.Claims;
using Dapper;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Clock;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;
using OrderPro.Modules.Ordering.Application.PublicApi;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Infrastructure.Carts;
using OrderPro.Modules.Ordering.Infrastructure.Database;
using OrderPro.Modules.Ordering.Infrastructure.Identity;
using OrderPro.Modules.Ordering.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class OrderingOfferCartPublicApiSqlTests
{
    [Fact]
    public async Task Sales_offer_api_preserves_authorization_and_existing_cart_receipt_replay()
    {
        string? configured = Environment.GetEnvironmentVariable("ORDERPRO_ORDERING_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(configured)) { Assert.Skip("Use a disposable loopback SQL Server."); }
        var admin = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master", Pooling = false };
        Assert.StartsWith("127.0.0.1,", admin.DataSource, StringComparison.Ordinal);
        string database = "OrderPro_OfferCartApi_" + Guid.NewGuid().ToString("N");
        string connection = new SqlConnectionStringBuilder(admin.ConnectionString) { InitialCatalog = database }.ConnectionString;
        CancellationToken ct = TestContext.Current.CancellationToken;
        Guid actor = Guid.NewGuid(), customer = Guid.NewGuid(), store = Guid.NewGuid(), product = Guid.NewGuid();
        const string key = "offer-cart-fixture";
        try
        {
            DbContextOptions<OrderingDbContext> options = new DbContextOptionsBuilder<OrderingDbContext>()
                .UseSqlServer(connection, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "ordering")).Options;
            Guid cartId;
            await using (var context = new OrderingDbContext(options))
            {
                await context.Database.MigrateAsync(ct);
                var owner = new OrderingUnitOfWork(context);
                var carts = new CartCommandRepository(OrderingPersistenceFixture.RepositoryContext(context));
                Cart cart = Cart.Create(actor, customer, store, DateTime.UtcNow).Value;
                cartId = cart.Id;
                var source = new { CustomerId = customer, StoreId = store, Lines = new PricingProductOfferLine[] { new(product, 2) } };
                Result<string> scoped = RoutingOperationGuard.ScopedKey(actor, key);
                Assert.True(scoped.IsSuccess);
                IdempotencyExecution<OrderingWriteModule, Result<Guid>> definition = OrderingIdempotency.Define("add_products_to_cart", scoped.Value, source);
                IBusinessIdempotency<OrderingWriteModule> executor = OrderingPersistenceFixture.Idempotency(context);
                Result<Guid> recorded = await owner.ExecuteSerializableAsync(async token =>
                {
                    carts.Add(cart);
                    return await executor.ExecuteAsync(definition, _ => Task.FromResult(Result.Success(cartId)), token);
                }, OrderingErrors.IdempotencyConflict, OrderingErrors.IdempotencyConflict, ct);
                Assert.True(recorded.IsSuccess);
            }
            await using (var context = new OrderingDbContext(options))
            {
                var owner = new OrderingUnitOfWork(context);
                var carts = new CartCommandRepository(OrderingPersistenceFixture.RepositoryContext(context));
                // Replay and conflict must not access the fresh-path external dependencies.
                var handler = new AddProductsToCartCommandHandler(carts, OrderingPersistenceFixture.Idempotency(context),
                    null!, null!, null!, owner, new DateTimeProvider());
                IServiceCollection services = new ServiceCollection().AddLogging();
                services.AddAuthorizationBuilder().AddPolicy("customer-carts:write", p => p.RequireClaim("permission", "customer-carts:write"));
                services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(OrderingOfferCartApi).Assembly));
                services.AddSingleton<IRequestHandler<AddProductsToCartCommand, Result<ReorderResultResponse>>>(handler);
                using ServiceProvider provider = services.BuildServiceProvider();
                var request = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", actor.ToString())], "fixture"))
                };
                request.Request.Headers.Authorization = "Bearer fixture-token";
                var caller = new OrderingCartCaller(new HttpContextAccessor { HttpContext = request }, provider.GetRequiredService<IAuthorizationService>());
                var api = new OrderingOfferCartApi(provider.GetRequiredService<ISender>(), caller);
                Assert.False(await api.AddOfferProductsAsync(customer, store, [new(product, 2)], key, ct));
                ((ClaimsIdentity)request.User.Identity!).AddClaim(new Claim("permission", "customer-carts:write"));
                // Historical replay deliberately returned an empty Added list; SalesAi interpreted it as false.
                Assert.False(await api.AddOfferProductsAsync(customer, store, [new(product, 2)], key, ct));
                Assert.False(await api.AddOfferProductsAsync(customer, store, [new(product, 3)], key, ct));
                Result<ReorderResultResponse> actual = await handler.Handle(new AddProductsToCartCommand(actor, "fixture-token",
                    customer, store, [new(product, 2)], key, PricingUserId: actor), ct);
                Assert.True(actual.IsSuccess);
                Assert.True(actual.Value.Replayed);
                Assert.Equal(cartId, actual.Value.CartId);
                Assert.Empty(actual.Value.Added);
            }
            await using var verify = new SqlConnection(connection);
            await verify.OpenAsync(ct);
            Assert.Equal(1, await verify.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM [ordering].[Carts]"));
            Assert.Equal(1, await verify.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM [ordering].[IdempotencyRecords] WHERE OperationName = 'add_products_to_cart'"));
        }
        finally
        {
            await using var master = new SqlConnection(admin.ConnectionString);
            await master.OpenAsync(CancellationToken.None);
            await master.ExecuteAsync($"IF DB_ID(N'{database}') IS NOT NULL BEGIN ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}]; END;");
        }
    }
}