using System.Net;
using System.Text;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Infrastructure.Http;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class InventoryAvailabilityClientTests
{
    [Fact]
    public async Task Positive_stock_is_returned()
    {
        Result<decimal> result = await Send(HttpStatusCode.OK, """{"available":4}""");

        Assert.True(result.IsSuccess);
        Assert.Equal(4m, result.Value);
    }

    [Fact]
    public async Task Zero_stock_is_a_value_not_an_internal_error()
    {
        Result<decimal> result = await Send(HttpStatusCode.OK, """{"available":0}""");

        Assert.True(result.IsSuccess);
        Assert.Equal(0m, result.Value);
    }

    [Fact]
    public async Task Forbidden_inventory_is_403_not_500()
    {
        Result<decimal> result = await Send(HttpStatusCode.Forbidden, """{"title":"Forbidden"}""");

        Assert.Equal(CartErrors.InventoryForbidden.Code, result.Error.Code);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
    }

    [Fact]
    public async Task Inventory_failure_is_a_problem_not_a_null_failure()
    {
        Result<decimal> result = await Send(HttpStatusCode.InternalServerError, "not-json");

        Assert.Equal(CartErrors.InventoryUnavailable.Code, result.Error.Code);
        Assert.Equal(ErrorType.Problem, result.Error.Type);
        Assert.NotEqual(Error.NullValue.Code, result.Error.Code);
    }

    private static async Task<Result<decimal>> Send(HttpStatusCode status, string body)
    {
        using var handler = new StubHandler(status, body);
        using var http = new HttpClient(handler, disposeHandler: false)
        {
            BaseAddress = new Uri("https://inventory.test/")
        };
        var client = new InventoryAvailabilityClient(http);
        return await client.GetAvailableAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "token",
            TestContext.Current.CancellationToken);
    }

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            HttpResponseMessage response = new(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
            return Task.FromResult(response);
        }
    }
}
