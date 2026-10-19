using System.Text.Json;
using OrderPro.Modules.FieldSales.Application.Capabilities.Queries.ServiceCapabilities;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Commands.Create;
using OrderPro.Modules.FieldSales.Presentation.SalesRoutes;
using OrderPro.Modules.FieldSales.Presentation.Visits;

namespace OrderPro.Modules.FieldSales.ContractTests;

public sealed class ApiContractTests
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public void UnifiedEnvelopeUsesCamelCaseContract()
    {
        var data = new ServiceCapabilityResponse(
            "FieldSales",
            ["sample"],
            "FieldSalesDatabase",
            "eventual");

        string json = JsonSerializer.Serialize(data, SerializerOptions);

        Assert.Contains("\"service\":\"FieldSales\"", json, StringComparison.Ordinal);
        Assert.Contains("\"dataOwnership\":\"FieldSalesDatabase\"", json, StringComparison.Ordinal);
        Assert.Contains("\"capabilities\":", json, StringComparison.Ordinal);
    }

    [Fact]
    public void OfflineResourceContractIncludesReplayFlag()
    {
        var dto = new FieldSalesResourceResponse(Guid.NewGuid(), true);
        string json = JsonSerializer.Serialize(dto, SerializerOptions);
        Assert.Contains("\"isReplay\":true", json, StringComparison.Ordinal);
    }

    [Fact]
    public void RouteCreationRequestDoesNotExposeTenantSelection()
    {
        var request = new CreateSalesRoute.Request { Name = "مسیر شمال", Code = "NORTH" };
        string json = JsonSerializer.Serialize(request, SerializerOptions);
        Assert.DoesNotContain("tenantId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("TenantId", typeof(CreateSalesRouteCommand).GetProperties().Select(x => x.Name));
    }

    [Fact]
    public void SalesRouteAdminCarriesEveryDjangoEditableRelationship()
    {
        string[] properties = typeof(UpdateSalesRoute.Request).GetProperties().Select(x => x.Name).ToArray();
        Assert.Contains(nameof(UpdateSalesRoute.Request.CityId), properties);
        Assert.Contains(nameof(UpdateSalesRoute.Request.SalesLineId), properties);
        Assert.Contains(nameof(UpdateSalesRoute.Request.VerificationPolicyId), properties);
        Assert.Contains(nameof(UpdateSalesRoute.Request.IsActive), properties);
        Assert.Contains(nameof(UpdateSalesRoute.Request.RowVersion), properties);
    }

    [Fact]
    public void OfflineMutationContractsDoNotExposeVisitorSelection()
    {
        var plan = new PlanVisit.Request
        {
            RouteId = Guid.NewGuid(),
            StoreId = Guid.NewGuid(),
            CustomerId = Guid.NewGuid(),
            VisitDate = DateTime.UtcNow.Date,
            Sequence = 1,
            ClientOperationId = "device-1"
        };
        var order = new SubmitAssistedOrder.Request
        {
            VisitId = Guid.NewGuid(),
            ClientOperationId = "device-2"
        };

        string planJson = JsonSerializer.Serialize(plan, SerializerOptions);
        string orderJson = JsonSerializer.Serialize(order, SerializerOptions);

        Assert.DoesNotContain("visitorId", planJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("visitorId", orderJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("VisitorId", typeof(PlanVisit.Request).GetProperties().Select(x => x.Name));
        Assert.DoesNotContain("VisitorId", typeof(SubmitAssistedOrder.Request).GetProperties().Select(x => x.Name));
    }
}
