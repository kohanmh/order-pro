using System.Text.Json;
using Asp.Versioning;
using Asp.Versioning.Builder;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.List;
using OrderPro.Modules.Customers.Application.Customers.Commands.AdjustCustomerCredit;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetStoreAccessGrants;
using OrderPro.Modules.Customers.Application.Customers.Commands.SetCustomerCreditLimit;
using OrderPro.Modules.Customers.Application.Customers.Commands.UpdateCustomer;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomer;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerStores;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetMyStores;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetOrderableBranches;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetServiceCapabilities;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.List;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStore;
using OrderPro.Modules.Customers.Presentation.Geography.Countries;
using OrderPro.Modules.Customers.Presentation.CustomerCategories;
using OrderPro.Modules.Customers.Presentation.Me;
using OrderPro.Modules.Customers.Presentation.StoreCategories;

namespace OrderPro.Modules.Customers.ContractTests;

public sealed class ApiContractTests
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Customer_store_mutations_expose_create_and_deactivate_without_an_edit_route()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Services.AddApiVersioning();
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton<ISender>(_ => throw new InvalidOperationException("Handlers are not run by this contract test."));
        await using WebApplication app = builder.Build();
        ApiVersionSet versions = app.NewApiVersionSet().HasApiVersion(new ApiVersion(1, 0)).Build();
        new MyStoreMutations().MapEndpoint(app.MapGroup("/v{version:apiVersion}").WithApiVersionSet(versions));

        RouteEndpoint[] routes = [.. ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()];
        RouteEndpoint[] storeRoutes = [.. routes.Where(route => route.RoutePattern.RawText!.Contains("/my-stores", StringComparison.Ordinal))];
        Assert.Equal(2, storeRoutes.Length);
        Assert.Contains(storeRoutes, route => route.RoutePattern.RawText!.EndsWith("/my-stores", StringComparison.Ordinal));
        Assert.Contains(routes, route => route.RoutePattern.RawText!.EndsWith("/deactivate", StringComparison.Ordinal));
        Assert.All(storeRoutes, route => Assert.Equal("POST", Assert.Single(route.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods)));
    }

    [Fact]
    public async Task Customer_store_postal_inquiry_is_posted_under_my_stores()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Services.AddApiVersioning();
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton<ISender>(_ => throw new InvalidOperationException("Handlers are not run by this contract test."));
        await using WebApplication app = builder.Build();
        ApiVersionSet versions = app.NewApiVersionSet().HasApiVersion(new ApiVersion(1, 0)).Build();
        new InquireMyStorePostalCode().MapEndpoint(app.MapGroup("/v{version:apiVersion}").WithApiVersionSet(versions));

        RouteEndpoint route = Assert.Single(((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints).OfType<RouteEndpoint>());
        Assert.EndsWith("/my-stores/postal-inquiry", route.RoutePattern.RawText, StringComparison.Ordinal);
        Assert.Equal("POST", Assert.Single(route.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods));
    }

    [Fact]
    public void MyStoresProjectionIncludesInactiveStatusAndOmitsOwnerIdentity()
    {
        var store = new MyStoreResponse(Guid.NewGuid(), "Store", "Street", "1234567890", false, 35.5m, 51.5m)
        {
            CurrentBranches = [new MyStoreBranch(Guid.NewGuid(), "Branch", "Vendor", true)]
        };
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(store, SerializerOptions));
        JsonElement row = document.RootElement;

        Assert.False(row.GetProperty("isActive").GetBoolean());
        Assert.Equal("1234567890", row.GetProperty("postalCode").GetString());
        Assert.Equal(35.5m, row.GetProperty("latitude").GetDecimal());
        Assert.Equal("Branch", row.GetProperty("currentBranches")[0].GetProperty("name").GetString());
        Assert.False(row.TryGetProperty("customerId", out _));
        Assert.False(row.TryGetProperty("userId", out _));
    }

    [Fact]
    public void CapabilityPayloadUsesCamelCaseContract()
    {
        var data = new ServiceCapabilityResponse(
            "Customer",
            ["sample"],
            "CustomerDatabase",
            "eventual");

        string json = JsonSerializer.Serialize(data, SerializerOptions);

        Assert.Contains("\"service\":\"Customer\"", json, StringComparison.Ordinal);
        Assert.Contains("\"dataOwnership\":\"CustomerDatabase\"", json, StringComparison.Ordinal);
        Assert.Contains("\"capabilities\":", json, StringComparison.Ordinal);
    }

    [Fact]
    public void AdministrationMutationsExposeConcurrencyAndIdempotencyWithoutTenantInput()
    {
        string[] properties = typeof(UpdateCustomerCommand).GetProperties().Select(x => x.Name).ToArray();
        Assert.Contains(nameof(UpdateCustomerCommand.RowVersion), properties);
        Assert.Contains(nameof(UpdateCustomerCommand.IdempotencyKey), properties);
        Assert.Contains(nameof(UpdateCustomerCommand.OutSourceID), properties);
        Assert.Contains(nameof(UpdateCustomerCommand.OutSourceStatusID), properties);
        Assert.Contains(nameof(UpdateCustomerCommand.OutSourceCompanyID), properties);
        Assert.DoesNotContain("TenantId", properties);
        Assert.DoesNotContain("UserId", properties);
    }

    [Fact]
    public void DiscountAudienceProjectionDoesNotExposeTenantOrUser()
    {
        string[] p = typeof(DiscountAudienceResponse).GetProperties().Select(x => x.Name).ToArray();
        Assert.DoesNotContain("TenantId", p);
        Assert.DoesNotContain("UserId", p);
        Assert.Contains("CustomerCategoryIds", p);
        Assert.Contains("StoreCategoryIds", p);
        Assert.Contains("AllowedPaymentMethodIds", p);
        Assert.Contains("AllowedDeliveryMethodIds", p);
    }

    [Fact]
    public void OrderableBranchesProjectionContainsNoCallerIdentity()
    {
        string[] p = typeof(OrderableBranchesResponse).GetProperties().Select(x => x.Name).ToArray();
        Assert.Contains("VendorBranchIds", p);
        Assert.DoesNotContain("TenantId", p);
        Assert.DoesNotContain("UserId", p);
    }

    [Fact]
    public void AdminLocationAndCategoryMutationsCannotChooseCallerScope()
    {
        foreach (Type type in new[] { typeof(CreateCountry.Request), typeof(CreateCustomerCategory.Request) })
        {
            string[] p = type.GetProperties().Select(x => x.Name).ToArray();
            Assert.DoesNotContain("TenantId", p);
            Assert.DoesNotContain("UserId", p);
        }
    }

    [Fact]
    public void CustomerListProjectionContainsNationalCodeAndCategories()
    {
        var properties = typeof(CustomerItemResponse).GetProperties().Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("NationalCode", properties);
        Assert.Contains("Categories", properties);
        Assert.DoesNotContain("TenantId", properties);
        Assert.DoesNotContain("UserId", properties);

        var category = typeof(CustomerListCategoryResponse).GetProperties().Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("Id", category);
        Assert.Contains("Name", category);
        Assert.Contains("Color", category);
    }

    [Fact]
    public void CustomerStoreListProjectionContainsBranchCount()
    {
        var properties = typeof(CustomerStoreResponse).GetProperties().Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("BranchCount", properties);
    }

    [Fact]
    public void CustomerAdminProjectionContainsEveryProfileAndFinancialField()
    {
        var properties = typeof(CustomerResponse).GetProperties().Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
        foreach (string required in new[]
                 {
                     "Code", "Name", "FirstName", "LastName", "NationalCode", "EconomicCode", "RegistrationNumber",
                     "Phone", "Address", "PostalCode", "OutSourceID", "OutSourceStatusID", "OutSourceCompanyID",
                     "CreditLimit", "CurrentCredit", "RemainingCredit",
                     "IsActive", "CreatedAt", "RowVersion"
                 })
        {
            Assert.Contains(required, properties);
        }
    }

    [Fact]
    public void StoreAdminProjectionContainsContactPresenceGroupingAndMethodRestrictions()
    {
        var properties = typeof(StoreResponse).GetProperties().Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
        foreach (string required in new[]
                 {
                     "Customer", "Name", "Code", "Phone", "Fax", "Address", "PostalCode", "Latitude", "Longitude",
                     "City", "TagCode", "NfcTagUid", "VisitQrCode", "Description", "DiscountPercent", "CategoryIds",
                     "Categories",
                     "AllowedPaymentMethodIds", "AllowedDeliveryMethodIds", "IsActive", "CreatedAt", "RowVersion",
                     "Coverage"
                 })
        {
            Assert.Contains(required, properties);
        }

        Assert.DoesNotContain("CustomerId", properties);
        var customer = typeof(StoreCustomerResponse).GetProperties().Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("Id", customer);
        Assert.Contains("Name", customer);
    }

    [Fact]
    public void UsedCreditRemainsSeparateFromProfileAndCreditLimitMutations()
    {
        Assert.DoesNotContain(
            typeof(UpdateCustomerCommand).GetProperties(),
            x => x.Name is "CurrentCredit" or "CreditLimit");
        Assert.Contains(typeof(SetCustomerCreditLimitCommand).GetProperties(), x => x.Name == "CreditLimit");
        Assert.Contains(typeof(AdjustCustomerCreditCommand).GetProperties(), x => x.Name == "TargetBalance");
    }

    [Fact]
    public void CategoryAdministrationPreservesIdentityAndOrderingFields()
    {
        var create = typeof(CreateCustomerCategory.Request).GetProperties().Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
        foreach (string required in new[] { "Name", "Slug", "Description", "Color", "SortOrder" })
        {
            Assert.Contains(required, create);
        }

        var storeCreate = typeof(CreateStoreCategory.Request).GetProperties().Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
        foreach (string required in new[] { "Name", "DiscountPercent", "IsDefault", "SortOrder" })
        {
            Assert.Contains(required, storeCreate);
        }

        var customerProjection = typeof(CustomerCategoryItemResponse).GetProperties().Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
        foreach (string required in new[] { "Name", "Slug", "Color", "IsActive" })
        {
            Assert.Contains(required, customerProjection);
        }

        var storeProjection = typeof(StoreCategoryItemResponse).GetProperties().Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
        foreach (string required in new[] { "Name", "DiscountPercent", "IsDefault" })
        {
            Assert.Contains(required, storeProjection);
        }
    }

    [Fact]
    public void StoreAccessGrantListGroupsStoresUnderCustomer()
    {
        var envelope = typeof(StoreAccessGrantsResponse).GetProperties().Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("Customers", envelope);
        Assert.Contains("Stores", envelope);

        var customer = typeof(StoreAccessGrantCustomerResponse).GetProperties().Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
        foreach (string required in new[] { "Id", "CustomerId", "CustomerName" })
        {
            Assert.Contains(required, customer);
        }

        var store = typeof(StoreAccessGrantStoreResponse).GetProperties().Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("Id", store);
        Assert.Contains("StoreId", store);
        Assert.Contains("StoreName", store);

        string json = JsonSerializer.Serialize(
            new StoreAccessGrantsResponse(
                [new StoreAccessGrantCustomerResponse(Guid.Empty, Guid.Empty, "customer")],
                [new StoreAccessGrantStoreResponse(Guid.Empty, Guid.Empty, "store")]),
            SerializerOptions);

        Assert.Contains("\"customers\"", json, StringComparison.Ordinal);
        Assert.Contains("\"stores\"", json, StringComparison.Ordinal);
        Assert.Contains("\"customerName\"", json, StringComparison.Ordinal);
        Assert.Contains("\"storeName\"", json, StringComparison.Ordinal);
    }
}
