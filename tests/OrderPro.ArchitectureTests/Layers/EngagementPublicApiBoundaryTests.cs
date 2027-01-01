using OrderPro.Modules.MarketingIntel.Bootstrapper;
using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.MarketingIntel;
using OrderPro.Modules.Engagement.Application.Abstractions.Ordering;
using OrderPro.Modules.Engagement.Bootstrapper;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.ListSegmentMembers;
using OrderPro.Modules.MarketingIntel.Infrastructure;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItems;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItemsByIds;
using OrderPro.Modules.Ordering.Bootstrapper;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class EngagementPublicApiBoundaryTests
{
    [Fact]
    public async Task Former_http_clients_respect_provider_authorization_and_typed_result_mapping()
    {
        using var config = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=fixture;User ID=writer;Password=unused",
            ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=fixture;User ID=reader;Password=unused"
        };
        IServiceCollection services = new ServiceCollection().AddLogging();
        services.AddSingleton<OrderPro.BuildingBlocks.Application.Clock.IDateTimeProvider, FixtureClock>();
        services.AddEngagementModule(config);
        services.AddMarketingIntelModule(config);
        services.AddOrderingModule(config);
        var fake = new ProviderQueries();
        services.AddSingleton<IRequestHandler<GetAdminOrderItemsQuery, Result<IReadOnlyList<AdminOrderItemResponse>>>>(fake);
        services.AddSingleton<IRequestHandler<GetAdminOrderItemsByIdsQuery, Result<IReadOnlyList<AdminOrderItemResponse>>>>(fake);
        services.AddSingleton<IRequestHandler<ListSegmentMembersQuery, Result<IReadOnlyList<Guid>>>>(fake);
        services.AddScoped<ISender>(sp => new Mediator(sp));

        using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        IServiceProvider sp = scope.ServiceProvider;
        IOrderingClient orders = sp.GetRequiredService<IOrderingClient>();
        IMarketingIntelAudience audience = sp.GetRequiredService<IMarketingIntelAudience>();
        Assert.NotEqual(sp.GetRequiredService<IEngagementPricingApi>().GetType(), sp.GetRequiredService<IEngagementReservationApi>().GetType());
        Assert.Contains("InProcess", sp.GetRequiredService<IEngagementDiscountClient>().GetType().Name, StringComparison.Ordinal);

        IHttpContextAccessor context = sp.GetRequiredService<IHttpContextAccessor>();
        CancellationToken ct = TestContext.Current.CancellationToken;
        context.HttpContext = new DefaultHttpContext();
        try
        {
            Assert.True((await orders.EnsureOrderItemsBelongToOrderAsync(fake.OrderId, [fake.ItemId], "token", ct)).IsFailure);
            Assert.Empty(await orders.GetOrderItemsAsync([fake.ItemId], "token", ct));
            Assert.True((await audience.GetSegmentUserIdsAsync(fake.SegmentId, "token", ct)).IsFailure);
            Assert.Equal(0, fake.Calls);

            context.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())], "fixture"));
            Assert.True((await orders.EnsureOrderItemsBelongToOrderAsync(fake.OrderId, [fake.ItemId], "token", ct)).IsFailure);
            Assert.Equal(0, fake.Calls);
            Result<IReadOnlyList<Guid>> members = await audience.GetSegmentUserIdsAsync(fake.SegmentId, "token", ct);
            Assert.True(members.IsSuccess);
            Assert.Equal(fake.MemberId, Assert.Single(members.Value));

            ((ClaimsIdentity)context.HttpContext.User.Identity!).AddClaim(new Claim("permission", "orders-read"));
            Assert.True((await orders.EnsureOrderItemsBelongToOrderAsync(fake.OrderId, [fake.ItemId], "token", ct)).IsSuccess);
            Assert.True((await orders.EnsureOrderItemsBelongToOrderAsync(Guid.NewGuid(), [fake.ItemId], "token", ct)).IsFailure);
            IReadOnlyDictionary<Guid, OrderItemSnapshot> items = await orders.GetOrderItemsAsync([fake.ItemId, Guid.Empty, fake.ItemId], "token", ct);
            Assert.Equal("Fixture product", items[fake.ItemId].Name);
            Assert.Equal(275m, items[fake.ItemId].UnitPrice);
            Assert.True((await audience.GetSegmentUserIdsAsync(fake.SegmentId, "", ct)).IsFailure);
            Assert.Equal(4, fake.Calls);
        }
        finally
        {
            context.HttpContext = null;
        }
    }

    private sealed class FixtureClock : OrderPro.BuildingBlocks.Application.Clock.IDateTimeProvider
    {
        public DateTime UtcNow => DateTime.UtcNow;
        public DateTime Now => DateTime.Now;
    }

    private sealed class ProviderQueries :
        IRequestHandler<GetAdminOrderItemsQuery, Result<IReadOnlyList<AdminOrderItemResponse>>>,
        IRequestHandler<GetAdminOrderItemsByIdsQuery, Result<IReadOnlyList<AdminOrderItemResponse>>>,
        IRequestHandler<ListSegmentMembersQuery, Result<IReadOnlyList<Guid>>>
    {
        public Guid OrderId { get; } = Guid.NewGuid();
        public Guid ItemId { get; } = Guid.NewGuid();
        public Guid SegmentId { get; } = Guid.NewGuid();
        public Guid MemberId { get; } = Guid.NewGuid();
        public int Calls { get; private set; }

        private AdminOrderItemResponse Item() => new(ItemId, OrderId, Guid.NewGuid(), Guid.NewGuid(), null,
            2, 275, 0, 0, "IRR", "Fixture product", "fixture");

        public Task<Result<IReadOnlyList<AdminOrderItemResponse>>> Handle(GetAdminOrderItemsQuery request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Result.Success<IReadOnlyList<AdminOrderItemResponse>>([Item()]));
        }

        public Task<Result<IReadOnlyList<AdminOrderItemResponse>>> Handle(GetAdminOrderItemsByIdsQuery request, CancellationToken cancellationToken)
        {
            Calls++;
            Assert.Equal(ItemId, Assert.Single(request.Ids));
            return Task.FromResult(Result.Success<IReadOnlyList<AdminOrderItemResponse>>([Item()]));
        }

        public Task<Result<IReadOnlyList<Guid>>> Handle(ListSegmentMembersQuery request, CancellationToken cancellationToken)
        {
            Calls++;
            Assert.Equal(SegmentId, request.SegmentId);
            return Task.FromResult(Result.Success<IReadOnlyList<Guid>>([MemberId]));
        }
    }
}
