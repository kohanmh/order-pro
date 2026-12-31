using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Http;
using OrderPro.Modules.FieldSales.PublicApi;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

public sealed class FieldSalesPublicApiGatewayTests
{
    [Fact]
    public async Task Known_visitor_routes_use_typed_api_and_never_fall_back_to_http()
    {
        var user = Guid.NewGuid();
        var visit = Guid.NewGuid();
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", user.ToString())], "fixture"))
        };
        context.Request.Headers.Authorization = "Bearer fixture-token";
        var api = new FixtureApi(visit);
        var adapter = new FieldSalesPublicApiGateway(api, new HttpContextAccessor { HttpContext = context });
        var gateway = new HttpAssistantGateway(new NoNetwork(), NullLogger<HttpAssistantGateway>.Instance, fieldSales: adapter);
        CancellationToken ct = TestContext.Current.CancellationToken;

        Result<string> plan = await gateway.SendAsync("Assistant.FieldSales", "GET", "v1/fieldsales/weekly-plans", "fixture-token", null, ct);
        Assert.True(plan.IsSuccess);
        using var json = JsonDocument.Parse(plan.Value);
        Assert.Equal(visit, json.RootElement.GetProperty("visits")[0].GetProperty("id").GetGuid());
        Assert.Equal(user, api.Actor);

        string body = JsonSerializer.Serialize(new { visitId = visit, outcome = "no_order", subjectId = Guid.NewGuid() });
        Result<string> completion = await gateway.SendAsync("Assistant.FieldSales", "POST", "v1/fieldsales/visits/complete", "fixture-token", body, ct);
        Assert.True(completion.IsSuccess);
        using var result = JsonDocument.Parse(completion.Value);
        Assert.Equal(visit, result.RootElement.GetProperty("id").GetGuid());
        Assert.True(result.RootElement.GetProperty("isReplay").GetBoolean());
        Assert.Equal(user, api.Actor);
        Assert.Equal("no_order", api.Outcome);

        Assert.True((await gateway.SendAsync("Assistant.FieldSales", "GET", "v1/fieldsales/weekly-plans", "other-token", null, ct)).IsFailure);
        Assert.True((await gateway.SendAsync("Assistant.FieldSales", "GET", "v1/fieldsales/admin/visits", "fixture-token", null, ct)).IsFailure);
        Assert.True((await gateway.SendAsync("Assistant.FieldSales", "POST", "v1/fieldsales/visits/complete", "fixture-token", "{", ct)).IsFailure);
        Assert.Equal(2, api.Calls);
    }

    private sealed class NoNetwork : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new InvalidOperationException("FieldSales must not use a network client.");
    }

    private sealed class FixtureApi(Guid visit) : IFieldSalesVisitApi
    {
        public Guid Actor { get; private set; }
        public string? Outcome { get; private set; }
        public int Calls { get; private set; }

        public Task<Result<FieldSalesWeeklyPlan>> GetWeeklyPlansAsync(Guid subjectId, CancellationToken cancellationToken)
        {
            Actor = subjectId;
            Calls++;
            var day = DateOnly.FromDateTime(DateTime.UtcNow);
            var row = new FieldSalesWeeklyVisit(visit, Guid.NewGuid(), Guid.NewGuid(), "Fixture", Guid.NewGuid(), day,
                1, "planned", "", "", null, null, null, null, DateTime.UtcNow, "", "", null, false, false, false);
            return Task.FromResult(Result.Success(new FieldSalesWeeklyPlan(day, day, 0, 1, 0, 1, 0, 1, [row])));
        }

        public Task<Result<FieldSalesVisitCompletion>> CompleteVisitAsync(Guid subjectId, Guid visitId,
            string outcome, string? note, Guid? assistedOrderId, CancellationToken cancellationToken)
        {
            Actor = subjectId;
            Outcome = outcome;
            Calls++;
            return Task.FromResult(Result.Success(new FieldSalesVisitCompletion(visitId, true)));
        }
    }
}
