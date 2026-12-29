using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Inventory;
using OrderPro.Modules.MarketingIntel.Infrastructure.Http;

namespace OrderPro.Modules.MarketingIntel.UnitTests;

public sealed class InventoryStockClientFailClosedTests
{
    [Fact]
    public async Task Active_condition_does_not_treat_http_500_as_in_stock()
    {
        InventoryStockCheck check = await Check(HttpStatusCode.InternalServerError, """{"available":9,"quantity":9}""");
        Assert.Equal(InventoryStockStatus.Unknown, check.Status);
        Assert.False(check.AllowsSend);
    }

    [Fact]
    public async Task Active_condition_does_not_treat_http_403_as_in_stock()
    {
        InventoryStockCheck check = await Check(HttpStatusCode.Forbidden, """{"available":9,"quantity":9}""");
        Assert.Equal(InventoryStockStatus.Unauthorized, check.Status);
        Assert.False(check.AllowsSend);
    }

    [Fact]
    public async Task Missing_base_address_is_not_in_stock_when_condition_is_active()
    {
        using var handler = new StubHandler(HttpStatusCode.OK, """{"available":9,"quantity":9}""");
        using var http = new HttpClient(handler);
        var client = new HttpInventoryStockClient(http, new HttpContextAccessor());

        InventoryStockCheck check = await client.CheckAsync(Guid.NewGuid(), TestContext.Current.CancellationToken);

        Assert.Equal(InventoryStockStatus.Unknown, check.Status);
        Assert.Equal("stock_configuration_incomplete", check.PublicReason);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Null_body_is_not_in_stock()
    {
        InventoryStockCheck check = await Check(HttpStatusCode.OK, "null");
        Assert.Equal(InventoryStockStatus.Unknown, check.Status);
    }

    [Fact]
    public async Task Invalid_json_is_not_in_stock()
    {
        InventoryStockCheck check = await Check(HttpStatusCode.OK, "{not-json");
        Assert.Equal(InventoryStockStatus.Unknown, check.Status);
    }

    [Fact]
    public async Task Missing_quantity_fields_are_not_in_stock()
    {
        InventoryStockCheck check = await Check(HttpStatusCode.OK, """{"productId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"}""");
        Assert.Equal(InventoryStockStatus.Unknown, check.Status);
    }

    [Fact]
    public async Task Timeout_is_not_in_stock()
    {
        using var handler = new TimeoutHandler();
        using var http = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://inventory.test/"),
            Timeout = TimeSpan.FromMilliseconds(50)
        };
        var client = new HttpInventoryStockClient(http, new HttpContextAccessor());

        InventoryStockCheck check = await client.CheckAsync(Guid.NewGuid(), TestContext.Current.CancellationToken);

        Assert.Equal(InventoryStockStatus.Unknown, check.Status);
        Assert.Equal("stock_timeout", check.PublicReason);
    }

    [Fact]
    public async Task Caller_cancellation_is_not_converted_to_in_stock()
    {
        using var handler = new TimeoutHandler();
        using HttpClient http = CreateHttp(handler);
        var client = new HttpInventoryStockClient(http, new HttpContextAccessor());
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.CheckAsync(Guid.NewGuid(), cts.Token));
    }

    [Fact]
    public async Task Zero_available_is_insufficient()
    {
        InventoryStockCheck check = await Check(HttpStatusCode.OK, """{"available":0,"quantity":0}""");
        Assert.Equal(InventoryStockStatus.Insufficient, check.Status);
    }

    [Fact]
    public async Task Positive_available_is_confirmed()
    {
        InventoryStockCheck check = await Check(HttpStatusCode.OK, """{"available":4,"quantity":0}""");
        Assert.Equal(InventoryStockStatus.Confirmed, check.Status);
    }

    [Fact]
    public async Task Missing_product_means_stock_condition_is_off()
    {
        using var handler = new StubHandler(HttpStatusCode.InternalServerError, "{}");
        using HttpClient http = CreateHttp(handler);
        var client = new HttpInventoryStockClient(http, new HttpContextAccessor());

        InventoryStockCheck check = await client.CheckAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal(InventoryStockStatus.ConditionOff, check.Status);
        Assert.Equal(0, handler.Calls);
    }

    private static async Task<InventoryStockCheck> Check(HttpStatusCode status, string body)
    {
        using var handler = new StubHandler(status, body);
        using HttpClient http = CreateHttp(handler);
        var client = new HttpInventoryStockClient(http, new HttpContextAccessor());
        return await client.CheckAsync(Guid.NewGuid(), TestContext.Current.CancellationToken);
    }

    private static HttpClient CreateHttp(HttpMessageHandler handler) =>
        new(handler) { BaseAddress = new Uri("http://inventory.test/") };

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }

    private sealed class TimeoutHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }
}