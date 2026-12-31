using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Customers.Application.Stores.Commands.PostalInquiry;
using OrderPro.Modules.Customers.Application.Stores.Queries.SuggestStoreAddress;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task HTTP_store_profile_inquires_creates_replays_and_deactivates_with_scoped_access()
    {
        ServiceDescriptor[] registrations = [];
        var postal = new CommandPostalProvider { Healthy = true };
        var cache = new StoreRegistrationSqlTests.TestMyStorePostalInquiryStore();
        var address = new QueryAddressLookup();
        IPricingQueryApi pricing = DispatchProxy.Create<IPricingQueryApi, StoreRegistrationSqlTests.PricingStub>();
        return WithDatabaseAsync(async (provider, ct) =>
        {
            QuerySeed seed = await SeedQueryCoverageAsync(provider, ct);
            await using WebApplication app = await StartContractServerAsync(registrations, ct);
            using HttpClient client = app.GetTestClient();
            const string profile = "customer-profile:read";
            string path = $"/v1/me/customers/{seed.Customer:D}/my-stores";

            JsonElement suggestion = await GetContractJsonAsync(client,
                "/v1/me/stores/address-suggestion?latitude=35.5&longitude=51.5", seed.Member, profile, ct);
            Assert.Equal("Fixture address", suggestion.GetProperty("address").GetString());
            using HttpResponseMessage invalid = await SendContractAsync(
                client, HttpMethod.Post, path + "/postal-inquiry", seed.Member, profile, ct, new { PostalCode = "123" });
            await AssertProblemAsync(invalid, HttpStatusCode.BadRequest, "Stores.InvalidPostalCode", ct);
            Assert.Equal(0, postal.Calls);
            using HttpResponseMessage inquiry = await SendContractAsync(
                client, HttpMethod.Post, path + "/postal-inquiry", seed.Member, profile, ct, new { PostalCode = "۱۲۳۴۵۶۷۸۹۰" });
            Assert.Equal(HttpStatusCode.OK, inquiry.StatusCode);
            JsonElement verified = await inquiry.Content.ReadFromJsonAsync<JsonElement>(ct);
            Assert.Equal(seed.City, verified.GetProperty("cityId").GetInt32());
            Assert.Equal("1234567890", verified.GetProperty("postalCode").GetString());
            Assert.Equal("Test address", verified.GetProperty("address").GetString());

            var operation = Guid.NewGuid();
            var registration = new { OperationId = operation, Name = "HTTP my store", PostalCode = "1234567890",
                VerificationId = verified.GetProperty("verificationId").GetGuid() };
            for (int repeat = 0; repeat < 2; repeat++)
            {
                using HttpResponseMessage response = await SendContractAsync(client, HttpMethod.Post, path, seed.Member, profile, ct, registration);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                JsonElement result = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
                Assert.Equal(operation, result.GetProperty("storeId").GetGuid());
                Assert.Equal(3, result.GetProperty("coverage").GetArrayLength());
            }

            var priceFixture = (StoreRegistrationSqlTests.PricingStub)pricing;
            Assert.Equal(1, priceFixture.CoverageCalls);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Store store = await db.Set<Store>().AsNoTracking().SingleAsync(row => row.Id == operation, ct);
                Assert.Equal((seed.Customer, (int?)seed.City, "Test address", true), (store.CustomerId, store.CityId, store.Address, store.IsActive));
                StoreVendorBranch link = await db.Set<StoreVendorBranch>().AsNoTracking().SingleAsync(row => row.StoreId == operation, ct);
                Assert.Equal(priceFixture.Branch.Id, link.VendorBranchId);
            });

            string activation = path + $"/{operation:D}/deactivate";
            using HttpResponseMessage outside = await SendContractAsync(client, HttpMethod.Post, activation, seed.Outsider, profile, ct);
            await AssertProblemAsync(outside, HttpStatusCode.NotFound, "Stores.NotFound", ct);
            await ExpectNoContentAsync(client, HttpMethod.Post, activation, seed.Member, profile, null, ct);
            await VerifyCommandStateAsync(provider, async db =>
                Assert.False((await db.Set<Store>().AsNoTracking().SingleAsync(row => row.Id == operation, ct)).IsActive));
        }, services =>
        {
            services.AddSingleton<IIdentityPostalInquiryApi>(postal)
                .AddSingleton<IMyStorePostalInquiryStore>(cache)
                .AddSingleton<IStoreAddressLookup>(address)
                .AddSingleton<IPricingCoverageApi>(pricing)
                .AddSingleton(pricing);
            registrations = [.. services];
        }, useDedicatedReadLogin: true);
    }

    [Fact]
    public Task HTTP_vendor_request_returns_created_conflict_and_a_workbook_containing_the_committed_request()
    {
        ServiceDescriptor[] registrations = [];
        IPricingQueryApi pricing = DispatchProxy.Create<IPricingQueryApi, StoreRegistrationSqlTests.PricingStub>();
        return WithDatabaseAsync(async (provider, ct) =>
        {
            QuerySeed seed = await SeedQueryCoverageAsync(provider, ct);
            var vendor = Guid.NewGuid();
            ((StoreRegistrationSqlTests.PricingStub)pricing).Vendors = [new(vendor, "NEW", "New vendor", true)];
            await using WebApplication app = await StartContractServerAsync(registrations, ct);
            using HttpClient client = app.GetTestClient();
            string requestPath = $"/v1/customers/{seed.Customer:D}/stores/{seed.Store:D}/vendor-branch-access-requests";
            const string profile = "customer-profile:read";
            var input = new { VendorId = vendor };
            using HttpResponseMessage created = await SendContractAsync(client, HttpMethod.Post, requestPath, seed.Restricted, profile, ct, input);
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            Guid request = (await created.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();
            using HttpResponseMessage repeat = await SendContractAsync(client, HttpMethod.Post, requestPath, seed.Restricted, profile, ct, input);
            await AssertProblemAsync(repeat, HttpStatusCode.Conflict,
                VendorBranchAccessRequestErrors.PendingRequestAlreadyExists.Code, ct);
            await VerifyCommandStateAsync(provider, async db =>
            {
                VendorBranchAccessRequest row = await db.Set<VendorBranchAccessRequest>().AsNoTracking().SingleAsync(item => item.VendorId == vendor, ct);
                Assert.Equal((request, seed.Restricted, seed.Customer, seed.Store, VendorBranchAccessRequestStatus.Pending),
                    (row.Id, row.RequestedByUserId, row.CustomerId, row.StoreId, row.Status));
            });

            using HttpResponseMessage export = await SendContractAsync(client, HttpMethod.Get,
                "/v1/customers/admin/vendor-branch-access-requests/export?vendorCode=NEW", seed.Member, "customers-export", ct);
            Assert.Equal(HttpStatusCode.OK, export.StatusCode);
            Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", export.Content.Headers.ContentType?.MediaType);
            await using Stream buffer = await export.Content.ReadAsStreamAsync(ct);
            using var workbook = SpreadsheetDocument.Open(buffer, isEditable: false);
            WorksheetPart sheet = Assert.Single(Assert.IsType<WorkbookPart>(workbook.WorkbookPart).WorksheetParts);
            Row[] rows = [.. sheet.Worksheet.Descendants<Row>()];
            Assert.Equal(2, rows.Length);
            Assert.Equal("Request ID", rows[0].Elements<Cell>().First().InnerText);
            Assert.Equal(request.ToString("D"), rows[1].Elements<Cell>().First().InnerText);
        }, services =>
        {
            services.AddSingleton(pricing);
            services.AddSingleton<IPricingVendorDirectoryApi>((StoreRegistrationSqlTests.PricingStub)pricing);
            registrations = [.. services];
        }, useDedicatedReadLogin: true);
    }
}
