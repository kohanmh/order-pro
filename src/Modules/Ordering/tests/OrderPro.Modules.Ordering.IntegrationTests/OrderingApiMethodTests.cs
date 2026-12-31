using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Methods;
using OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethods;
using OrderPro.Modules.Ordering.Application.PublicApi;
using OrderPro.Modules.Ordering.Infrastructure.Identity;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class OrderingApiMethodTests
{
    [Theory]
    [InlineData("payment")]
    [InlineData("delivery")]
    public async Task Active_methods_require_order_read_and_query_only_the_selected_kind(string kind)
    {
        var handler = new Methods(kind);
        using ServiceProvider services = new ServiceCollection()
            .AddSingleton<IRequestHandler<GetOrderMethodsQuery, Result<IReadOnlyList<OrderMethodResponse>>>>(handler)
            .BuildServiceProvider();
        var identity = new ClaimsIdentity("fixture");
        var context = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
        var api = new OrderingApi(new Mediator(services), NullLogger<OrderingApi>.Instance, new OrderingCaller(context));
        CancellationToken ct = TestContext.Current.CancellationToken;
        Assert.True((await api.GetActiveMethodIdsAsync(kind, ct)).IsFailure);
        identity.AddClaim(new Claim("permission", "orders-read"));
        Assert.Equal(handler.Id, Assert.Single((await api.GetActiveMethodIdsAsync(kind, ct)).Value));
    }

    private sealed class Methods(string kind) : IRequestHandler<GetOrderMethodsQuery, Result<IReadOnlyList<OrderMethodResponse>>>
    {
        public Guid Id { get; } = Guid.NewGuid();

        public Task<Result<IReadOnlyList<OrderMethodResponse>>> Handle(GetOrderMethodsQuery request, CancellationToken cancellationToken)
        {
            Assert.True(request.ActiveOnly);
            Assert.Equal(kind, request.Kind);
            return Task.FromResult(Result.Success<IReadOnlyList<OrderMethodResponse>>(
                [new(Id, kind, "A", "Method", "", 0, false, true, false, false, "", false)]));
        }
    }
}
