using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using System.Net;
using OrderPro.BuildingBlocks.Application.Authentication;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Asp.Versioning;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.Modules.Catalog.Domain.ProductStockAlerts;
using OrderPro.Modules.Ordering.PublicApi;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.Modules.FieldSales.PublicApi;

namespace OrderPro.Modules.Catalog.IntegrationTests;

public sealed partial class CatalogProductFlowsSqlTests
{
    [Theory]
    [InlineData("brands", "brands")]
    [InlineData("categories", "categories")]
    [InlineData("tax-rates", "tax-rates")]
    [InlineData("homepage-sections", "homepage-sections")]
    public async Task Admin_resource_lifecycle_runs_through_http_and_commits_to_sql(string route, string permission)
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        await using WebApplication app = await StartCatalogHttpAsync(catalog);
        using HttpClient client = app.GetTestClient();
        CancellationToken ct = catalog.Token;
        string path = $"/v1/catalog/admin/{route}";

        using HttpResponseMessage anonymous = await client.GetAsync(path, ct);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using HttpResponseMessage forbidden = await SendCatalogAsync(client, HttpMethod.Get, path, "unrelated", ct);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using HttpResponseMessage invalid = await SendCatalogAsync(client, HttpMethod.Post, path, permission + "-create", ct, new { });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal("application/problem+json", invalid.Content.Headers.ContentType?.MediaType);

        using HttpResponseMessage created = await SendCatalogAsync(client, HttpMethod.Post, path, permission + "-create", ct,
            ResourceBody("Initial", "create"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Guid id = (await created.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();

        using HttpResponseMessage replay = await SendCatalogAsync(client, HttpMethod.Post, path, permission + "-create", ct,
            ResourceBody("Initial", "create"));
        Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        Assert.Equal(id, (await replay.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid());
        using HttpResponseMessage conflict = await SendCatalogAsync(client, HttpMethod.Post, path, permission + "-create", ct,
            ResourceBody("Changed", "create"));
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);

        using HttpResponseMessage invalidPage = await SendCatalogAsync(client, HttpMethod.Get,
            path + "?page=bad&pageSize=10", permission + "-read", ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPage.StatusCode);

        using HttpResponseMessage list = await SendCatalogAsync(client, HttpMethod.Get, path + "?page=1&pageSize=10", permission + "-read", ct);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        string itemPath = $"{path}/{id:D}";
        using HttpResponseMessage item = await SendCatalogAsync(client, HttpMethod.Get, itemPath, permission + "-read", ct);
        Assert.Equal(HttpStatusCode.OK, item.StatusCode);
        string version = await ReadStateAsync("Initial");

        using HttpResponseMessage updated = await SendCatalogAsync(client, HttpMethod.Put, itemPath, permission + "-update", ct,
            ResourceBody("Updated", "update", version));
        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        string updatedVersion = await ReadStateAsync("Updated");
        Assert.NotEqual(version, updatedVersion);
        using HttpResponseMessage stale = await SendCatalogAsync(client, HttpMethod.Put, itemPath, permission + "-update", ct,
            ResourceBody("Stale", "stale", version));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(updatedVersion, await ReadStateAsync("Updated"));

        using HttpResponseMessage invalidDelete = await SendCatalogAsync(client, HttpMethod.Delete,
            itemPath + "?idempotencyKey=invalid-delete&rowVersion=bad", permission + "-delete", ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalidDelete.StatusCode);

        if (route == "homepage-sections")
        {
            using HttpResponseMessage activation = await SendCatalogAsync(client, HttpMethod.Patch, itemPath + "/activation",
                permission + "-update", ct, new { IsActive = false, IdempotencyKey = "deactivate" });
            Assert.Equal(HttpStatusCode.NoContent, activation.StatusCode);
            await catalog.ReadAsync(async db => Assert.False((await db.Set<HomepageSection>().SingleAsync(row => row.Id == id, ct)).IsActive));
            updatedVersion = await ReadStateAsync("Updated");
        }

        string deletePath = $"{itemPath}?idempotencyKey=delete&rowVersion={Uri.EscapeDataString(updatedVersion)}";
        using HttpResponseMessage deleted = await SendCatalogAsync(client, HttpMethod.Delete, deletePath, permission + "-delete", ct);
        Assert.Equal(route == "categories" ? HttpStatusCode.OK : HttpStatusCode.NoContent, deleted.StatusCode);

        await catalog.ReadAsync(async db =>
        {
            switch (route)
            {
                case "brands":
                    Assert.False((await db.Set<Brand>().SingleAsync(row => row.Id == id, ct)).IsActive);
                    break;
                case "tax-rates":
                    Assert.False((await db.Set<TaxRate>().SingleAsync(row => row.Id == id, ct)).IsActive);
                    break;
                case "categories":
                    Assert.False((await db.Set<Category>().SingleAsync(row => row.Id == id, ct)).IsActive);
                    break;
                default:
                    Assert.False(await db.Set<HomepageSection>().AnyAsync(row => row.Id == id, ct));
                    break;
            }
        });

        using HttpResponseMessage missing = await SendCatalogAsync(client, HttpMethod.Get, $"{path}/{Guid.NewGuid():D}", permission + "-read", ct);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        async Task<string> ReadStateAsync(string expected)
        {
            byte[] versionBytes = [];
            await catalog.ReadAsync(async db =>
            {
                switch (route)
                {
                    case "brands":
                        Brand brand = await db.Set<Brand>().SingleAsync(row => row.Id == id, ct);
                        Assert.Equal(expected, brand.Name);
                        versionBytes = brand.RowVersion;
                        break;
                    case "tax-rates":
                        TaxRate tax = await db.Set<TaxRate>().SingleAsync(row => row.Id == id, ct);
                        Assert.Equal(expected, tax.Name);
                        versionBytes = tax.RowVersion;
                        break;
                    case "categories":
                        Category category = await db.Set<Category>().SingleAsync(row => row.Id == id, ct);
                        Assert.Equal(expected, category.Name);
                        versionBytes = category.RowVersion;
                        break;
                    default:
                        HomepageSection section = await db.Set<HomepageSection>().SingleAsync(row => row.Id == id, ct);
                        Assert.Equal(expected, section.Title);
                        versionBytes = section.RowVersion;
                        break;
                }
            });
            return Convert.ToBase64String(versionBytes);
        }
    }

    [Theory]
    [InlineData("admin/products/selection", "products-read", true)]
    [InlineData("admin/products/ids", "products-read", true)]
    [InlineData("admin/wishlist-items?page=1&pageSize=10", "wishlist-read", false)]
    [InlineData("intelligence/products?page=1&pageSize=10", "authenticated", false)]
    [InlineData("admin/categories?page=1&pageSize=10", "categories-read", false)]
    [InlineData("admin/categories/all", "categories-read", true)]
    [InlineData("admin/products?page=1&pageSize=10", "products-read", false)]
    [InlineData("admin/product-images?page=1&pageSize=10", "product-images-read", false)]
    [InlineData("admin/homepage-section-products?page=1&pageSize=10", "homepage-sections-read", false)]
    [InlineData("categories?page=1&pageSize=10", "customer-catalog:read", false)]
    [InlineData("categories/all", "customer-catalog:read", true)]
    [InlineData("categories/root?page=1&pageSize=10", "customer-catalog:read", false)]
    [InlineData("brands?page=1&pageSize=10", "customer-catalog:read", false)]
    [InlineData("tax-rates/all", "authenticated", true)]
    [InlineData("admin/maintenance/products-without-category", "catalog-maintenance", false)]
    public async Task Catalog_query_routes_return_their_json_contract_from_sql(string route, string permission, bool array)
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        await using WebApplication app = await StartCatalogHttpAsync(catalog);
        using HttpClient client = app.GetTestClient();
        using HttpResponseMessage response = await SendCatalogAsync(client, HttpMethod.Get, "/v1/catalog/" + route, permission, catalog.Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        JsonElement json = await response.Content.ReadFromJsonAsync<JsonElement>(catalog.Token);
        Assert.Equal(array ? JsonValueKind.Array : JsonValueKind.Object, json.ValueKind);
        if (route.Contains("categories", StringComparison.Ordinal))
        {
            Assert.Contains("Fixture category", json.GetRawText(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Product_and_stock_alert_map_success_validation_and_duplicate_to_HTTP()
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        await using WebApplication app = await StartCatalogHttpAsync(catalog);
        using HttpClient client = app.GetTestClient();
        CancellationToken ct = catalog.Token;
        const string productPath = "/v1/catalog/admin/products";
        using HttpResponseMessage invalid = await SendCatalogAsync(client, HttpMethod.Post, productPath, "products-create", ct, new { });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using HttpResponseMessage created = await SendCatalogAsync(client, HttpMethod.Post, productPath, "products-create", ct,
            catalog.ProductCommand("http-product"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Guid id = (await created.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();
        catalog.OfferProductId = id;
        using HttpResponseMessage lookup = await SendCatalogAsync(client, HttpMethod.Post, "/v1/catalog/products/lookup",
            "authenticated", ct, new { Ids = new[] { id } });
        Assert.Equal(HttpStatusCode.OK, lookup.StatusCode);
        Assert.Contains("sku-http-product", await lookup.Content.ReadAsStringAsync(ct), StringComparison.Ordinal);

        using HttpResponseMessage permitted = await SendCatalogAsync(client, HttpMethod.Post, "/v1/catalog/products/permitted-ids",
            "customer-catalog:read", ct, new { ProductIds = new[] { id } });
        Assert.Equal(HttpStatusCode.OK, permitted.StatusCode);
        Assert.Equal(id, Assert.Single((await permitted.Content.ReadFromJsonAsync<Guid[]>(ct))!));
        using HttpResponseMessage facts = await SendCatalogAsync(client, HttpMethod.Get, $"/v1/catalog/products/{id:D}/discount-facts",
            "customer-catalog:read", ct);
        Assert.Equal(HttpStatusCode.OK, facts.StatusCode);
        Assert.Equal(id, (await facts.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("productId").GetGuid());
        using HttpResponseMessage batch = await SendCatalogAsync(client, HttpMethod.Post, "/v1/catalog/products/discount-facts",
            "customer-catalog:read", ct, new { ProductIds = new[] { id }, catalog.CustomerId, catalog.StoreId });
        Assert.Equal(HttpStatusCode.OK, batch.StatusCode);
        Assert.Equal(id, Assert.Single((await batch.Content.ReadFromJsonAsync<JsonElement>(ct)).EnumerateArray()).GetProperty("productId").GetGuid());

        const string alertPath = "/v1/catalog/product-stock-alerts";
        var body = new { catalog.CustomerId, catalog.StoreId, VendorProductId = catalog.OfferId };
        using HttpResponseMessage invalidAlert = await SendCatalogAsync(client, HttpMethod.Post, alertPath, "customer-catalog:read", ct, new { });
        Assert.Equal(HttpStatusCode.BadRequest, invalidAlert.StatusCode);
        using HttpResponseMessage alert = await SendCatalogAsync(client, HttpMethod.Post, alertPath, "customer-catalog:read", ct, body);
        Assert.Equal(HttpStatusCode.Created, alert.StatusCode);
        Guid alertId = (await alert.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();
        using HttpResponseMessage duplicate = await SendCatalogAsync(client, HttpMethod.Post, alertPath, "customer-catalog:read", ct, body);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        await catalog.ReadAsync(async db =>
        {
            Assert.Equal(id, (await db.Set<Product>().SingleAsync(ct)).Id);
            ProductStockAlert saved = await db.Set<ProductStockAlert>().SingleAsync(ct);
            Assert.Equal(alertId, saved.Id);
            Assert.Equal(Guid.Parse("11111111-2222-3333-4444-555555555555"), saved.UserId);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Image_routes_validate_create_update_and_archive_with_SQL_readback(bool global)
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        Guid productId = (await catalog.SendAsync(catalog.ProductCommand("images"))).Value;
        await using WebApplication app = await StartCatalogHttpAsync(catalog);
        using HttpClient client = app.GetTestClient();
        CancellationToken ct = catalog.Token;
        const string globalPath = "/v1/catalog/admin/product-images";
        string productPath = $"/v1/catalog/admin/products/{productId:D}/images";
        string path = global ? globalPath : productPath;

        using HttpResponseMessage invalid = await SendCatalogAsync(client, HttpMethod.Post, path, "product-images-create", ct, new { });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using HttpResponseMessage created = await SendCatalogAsync(client, HttpMethod.Post, path, "product-images-create", ct,
            new { ProductId = productId, ImagePath = "product/first.jpg", IdempotencyKey = "image-create" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Guid id = (await created.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();

        using HttpResponseMessage detail = await SendCatalogAsync(client, HttpMethod.Get, $"{globalPath}/{id:D}", "product-images-read", ct);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.Contains("first.jpg", await detail.Content.ReadAsStringAsync(ct), StringComparison.Ordinal);
        using HttpResponseMessage listing = await SendCatalogAsync(client, HttpMethod.Get, productPath + "?page=1&pageSize=10", "product-images-read", ct);
        Assert.Equal(HttpStatusCode.OK, listing.StatusCode);
        Assert.Contains(id.ToString(), await listing.Content.ReadAsStringAsync(ct), StringComparison.OrdinalIgnoreCase);
        using HttpResponseMessage missing = await SendCatalogAsync(client, HttpMethod.Get, $"{globalPath}/{Guid.NewGuid():D}", "product-images-read", ct);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        string version = Convert.ToBase64String((await ReadImageAsync()).RowVersion);
        using HttpResponseMessage updated = await SendCatalogAsync(client, HttpMethod.Put, $"{path}/{id:D}", "product-images-update", ct,
            new { ProductId = productId, ImagePath = "product/updated.jpg", IdempotencyKey = "image-update", RowVersion = version });
        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        ProductImage saved = await ReadImageAsync();
        Assert.Equal("product/updated.jpg", saved.ImagePath);
        Assert.Equal(productId, saved.ProductId);

        string updatedVersion = Uri.EscapeDataString(Convert.ToBase64String(saved.RowVersion));
        using HttpResponseMessage removed = await SendCatalogAsync(client, HttpMethod.Delete,
            $"{globalPath}/{id:D}?rowVersion={updatedVersion}&idempotencyKey=image-delete", "product-images-delete", ct);
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.True((await ReadImageAsync()).IsArchived);

        async Task<ProductImage> ReadImageAsync()
        {
            await using AsyncServiceScope scope = catalog.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<OrderPro.Modules.Catalog.Infrastructure.Database.CatalogDbContext>()
                .Set<ProductImage>().AsNoTracking().SingleAsync(row => row.Id == id, ct);
        }
    }

    [Theory]
    [InlineData("GET", "admin/products/export", "products-export", true)]
    [InlineData("POST", "admin/products/export", "products-export", true)]
    [InlineData("POST", "admin/products/selection", "products-read", true)]
    [InlineData("POST", "admin/products/query", "products-read", false)]
    public async Task Admin_product_search_variants_return_seeded_product(string method, string route, string permission, bool array)
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        Guid productId = (await catalog.SendAsync(catalog.ProductCommand("search-http"))).Value;
        await using WebApplication app = await StartCatalogHttpAsync(catalog);
        using HttpClient client = app.GetTestClient();
        CancellationToken ct = catalog.Token;
        using HttpResponseMessage response = await SendCatalogAsync(client, new HttpMethod(method), "/v1/catalog/" + route,
            permission, ct, method == "POST" ? new { Page = 1, PageSize = 10 } : null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement json = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal(array ? JsonValueKind.Array : JsonValueKind.Object, json.ValueKind);
        Assert.Contains(permission == "products-export" ? "sku-search-http" : productId.ToString(), json.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Admin_product_changes_validate_version_and_persist_activation_and_archival()
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        OrderPro.Modules.Catalog.Application.Products.Commands.CreateProduct.CreateProductCommand input = catalog.ProductCommand("edit");
        Guid id = (await catalog.SendAsync(input)).Value;
        Guid bulkId = (await catalog.SendAsync(catalog.ProductCommand("bulk-seed"))).Value;
        await using WebApplication app = await StartCatalogHttpAsync(catalog);
        using HttpClient client = app.GetTestClient();
        CancellationToken ct = catalog.Token;
        string path = $"/v1/catalog/admin/products/{id:D}";

        using HttpResponseMessage detail = await SendCatalogAsync(client, HttpMethod.Get, path, "products-read", ct);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.Contains(input.Sku, await detail.Content.ReadAsStringAsync(ct), StringComparison.Ordinal);
        using HttpResponseMessage missing = await SendCatalogAsync(client, HttpMethod.Get,
            $"/v1/catalog/admin/products/{Guid.NewGuid():D}", "products-read", ct);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        string version = Convert.ToBase64String((await ReadProductAsync(id)).RowVersion);
        var update = new { Name = "Updated", input.Slug, input.Sku, input.Unit, input.MinOrderQuantity, input.MaxOrderQuantity,
            input.PackSize, input.PiecesPerCarton, input.CategoryIds, Price = 21, IdempotencyKey = "edit-http", RowVersion = version };
        using HttpResponseMessage invalid = await SendCatalogAsync(client, HttpMethod.Put, path, "products-update", ct,
            update with { RowVersion = "bad" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using HttpResponseMessage edited = await SendCatalogAsync(client, HttpMethod.Put, path, "products-update", ct, update);
        Assert.Equal(HttpStatusCode.NoContent, edited.StatusCode);
        Assert.Equal("Updated", (await ReadProductAsync(id)).Name);

        using HttpResponseMessage activated = await SendCatalogAsync(client, HttpMethod.Patch, path + "/activation", "products-update", ct,
            new { IsActive = false, IdempotencyKey = "deactivate" });
        Assert.Equal(HttpStatusCode.NoContent, activated.StatusCode);
        Assert.False((await ReadProductAsync(id)).IsActive);
        string currentVersion = Uri.EscapeDataString(Convert.ToBase64String((await ReadProductAsync(id)).RowVersion));
        using HttpResponseMessage archived = await SendCatalogAsync(client, HttpMethod.Delete,
            $"{path}?rowVersion={currentVersion}&idempotencyKey=archive", "products-delete", ct);
        Assert.Equal(HttpStatusCode.NoContent, archived.StatusCode);

        const string bulkPath = "/v1/catalog/admin/products/bulk-archive";
        using HttpResponseMessage invalidBulk = await SendCatalogAsync(client, HttpMethod.Post, bulkPath, "products-delete", ct,
            new { Items = Array.Empty<object>(), IdempotencyKey = "bulk" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidBulk.StatusCode);
        string bulkVersion = Convert.ToBase64String((await ReadProductAsync(bulkId)).RowVersion);
        var bulkBody = new { Items = new[] { new { Id = bulkId, RowVersion = bulkVersion } }, IdempotencyKey = "bulk" };
        using HttpResponseMessage bulk = await SendCatalogAsync(client, HttpMethod.Post, bulkPath, "products-delete", ct, bulkBody);
        Assert.Equal(HttpStatusCode.NoContent, bulk.StatusCode);
        Product archivedBulk = await ReadProductAsync(bulkId);
        Assert.False(archivedBulk.IsActive);
        using HttpResponseMessage bulkReplay = await SendCatalogAsync(client, HttpMethod.Post, bulkPath, "products-delete", ct, bulkBody);
        Assert.Equal(HttpStatusCode.NoContent, bulkReplay.StatusCode);
        Assert.Equal(archivedBulk.RowVersion, (await ReadProductAsync(bulkId)).RowVersion);
        await catalog.ReadAsync(async db =>
        {
            IdempotencyRecord receipt = await db.Set<IdempotencyRecord>()
                .AsNoTracking().SingleAsync(row => row.IdempotencyKey == "bulk", ct);
            Assert.Equal((1, (Guid?)bulkId), (receipt.ResultVersion, receipt.ResourceId));
            Assert.Null(receipt.Result);
        });

        async Task<Product> ReadProductAsync(Guid productId)
        {
            await using AsyncServiceScope scope = catalog.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<OrderPro.Modules.Catalog.Infrastructure.Database.CatalogDbContext>()
                .Set<Product>().AsNoTracking().SingleAsync(row => row.Id == productId, ct);
        }
    }

    [Theory]
    [InlineData("capabilities", "authenticated", false)]
    [InlineData("homepage", "customer-catalog:read", true)]
    [InlineData("wishlist", "customer-wishlist:write", true)]
    [InlineData("products?page=1&pageSize=10", "customer-catalog:read", false)]
    [InlineData("products/search?q=fixture", "customer-catalog:read", false)]
    public async Task Storefront_and_capabilities_return_expected_empty_or_default_contract(string route, string permission, bool array)
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        await using WebApplication app = await StartCatalogHttpAsync(catalog);
        using HttpClient client = app.GetTestClient();
        using HttpResponseMessage response = await SendCatalogAsync(client, HttpMethod.Get, "/v1/catalog/" + route, permission, catalog.Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement json = await response.Content.ReadFromJsonAsync<JsonElement>(catalog.Token);
        Assert.Equal(array ? JsonValueKind.Array : JsonValueKind.Object, json.ValueKind);
        if (array)
        {
            Assert.Empty(json.EnumerateArray());
        }
    }

    [Fact]
    public async Task Admin_maintenance_distinguishes_report_from_invalid_action_and_rebuilds_index()
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        Assert.True((await catalog.SendAsync(catalog.ProductCommand("maintenance"))).IsSuccess);
        await using WebApplication app = await StartCatalogHttpAsync(catalog);
        using HttpClient client = app.GetTestClient();
        CancellationToken ct = catalog.Token;
        const string path = "/v1/catalog/admin/maintenance/products-without-category";
        using HttpResponseMessage invalid = await SendCatalogAsync(client, HttpMethod.Post, path, "catalog-maintenance", ct,
            new { Action = "assign" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using HttpResponseMessage report = await SendCatalogAsync(client, HttpMethod.Post, path, "catalog-maintenance", ct,
            new { Action = "report" });
        Assert.Equal(HttpStatusCode.OK, report.StatusCode);
        using HttpResponseMessage rebuild = await SendCatalogAsync(client, HttpMethod.Post,
            "/v1/catalog/admin/maintenance/rebuild-search-index?apply=true&limit=10", "catalog-maintenance", ct);
        Assert.Equal(HttpStatusCode.OK, rebuild.StatusCode);
        await catalog.ReadAsync(async db =>
            Assert.True((await db.Set<Product>().SingleAsync(ct)).IsActive));
    }

    [Fact]
    public async Task Wishlist_toggle_and_admin_delete_persist_the_authenticated_users_selection()
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        Guid id = (await catalog.SendAsync(catalog.ProductCommand("wishlist"))).Value;
        await using WebApplication app = await StartCatalogHttpAsync(catalog);
        using HttpClient client = app.GetTestClient();
        CancellationToken ct = catalog.Token;

        using HttpResponseMessage missing = await SendCatalogAsync(client, HttpMethod.Post,
            $"/v1/catalog/wishlist/{Guid.NewGuid():D}/toggle", "customer-wishlist:write", ct);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using HttpResponseMessage toggled = await SendCatalogAsync(client, HttpMethod.Post,
            $"/v1/catalog/wishlist/{id:D}/toggle", "customer-wishlist:write", ct);
        Assert.Equal(HttpStatusCode.OK, toggled.StatusCode);
        Guid itemId = Guid.Empty;
        await catalog.ReadAsync(async db =>
        {
            OrderPro.Modules.Catalog.Domain.WishlistItems.WishlistItem item = await db.Set<OrderPro.Modules.Catalog.Domain.WishlistItems.WishlistItem>().SingleAsync(ct);
            Assert.Equal(id, item.ProductId);
            itemId = item.Id;
        });
        using HttpResponseMessage deleted = await SendCatalogAsync(client, HttpMethod.Delete,
            $"/v1/catalog/admin/wishlist-items/{itemId:D}", "wishlist-delete", ct);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await catalog.ReadAsync(async db =>
            Assert.False(await db.Set<OrderPro.Modules.Catalog.Domain.WishlistItems.WishlistItem>().AnyAsync(ct)));
    }

    [Fact]
    public async Task Storefront_product_requests_distinguish_missing_context_and_missing_products()
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        await using WebApplication app = await StartCatalogHttpAsync(catalog);
        using HttpClient client = app.GetTestClient();
        CancellationToken ct = catalog.Token;
        const string permission = "customer-catalog:read";
        var missing = Guid.NewGuid();
        string scope = $"customerId={catalog.CustomerId:D}&storeId={catalog.StoreId:D}";
        string productPath = $"/v1/catalog/products/{missing:D}";

        using HttpResponseMessage noContext = await SendCatalogAsync(client, HttpMethod.Get, productPath, permission, ct);
        Assert.Equal(HttpStatusCode.BadRequest, noContext.StatusCode);
        using HttpResponseMessage detail = await SendCatalogAsync(client, HttpMethod.Get, $"{productPath}?{scope}", permission, ct);
        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
        using HttpResponseMessage barcode = await SendCatalogAsync(client, HttpMethod.Get,
            $"/v1/catalog/barcode-search?barcode=missing&{scope}", permission, ct);
        Assert.Equal(HttpStatusCode.NotFound, barcode.StatusCode);
        using HttpResponseMessage requiredBarcode = await SendCatalogAsync(client, HttpMethod.Get,
            $"/v1/catalog/barcode-search?{scope}", permission, ct);
        Assert.Equal(HttpStatusCode.BadRequest, requiredBarcode.StatusCode);
        using HttpResponseMessage related = await SendCatalogAsync(client, HttpMethod.Get,
            $"{productPath}/related?{scope}", permission, ct);
        Assert.Equal(HttpStatusCode.OK, related.StatusCode);
        Assert.Empty((await related.Content.ReadFromJsonAsync<Guid[]>(ct))!);
        Guid foundId = (await catalog.SendAsync(catalog.ProductCommand("storefront-detail") with { Barcode = "123456789" })).Value;
        using HttpResponseMessage found = await SendCatalogAsync(client, HttpMethod.Get,
            $"/v1/catalog/products/{foundId:D}?{scope}", permission, ct);
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        Assert.Contains("sku-storefront-detail", await found.Content.ReadAsStringAsync(ct), StringComparison.Ordinal);

        using HttpResponseMessage intelligence = await SendCatalogAsync(client, HttpMethod.Get,
            $"/v1/catalog/intelligence/products/{foundId:D}", "authenticated", ct);
        Assert.Equal(HttpStatusCode.OK, intelligence.StatusCode);
        Assert.Contains(foundId.ToString(), await intelligence.Content.ReadAsStringAsync(ct), StringComparison.OrdinalIgnoreCase);

        using HttpResponseMessage substitutes = await SendCatalogAsync(client, HttpMethod.Get,
            $"{productPath}/substitutes?{scope}", permission, ct);
        Assert.Equal(HttpStatusCode.OK, substitutes.StatusCode);
        Assert.Empty((await substitutes.Content.ReadFromJsonAsync<JsonElement>(ct)).EnumerateArray());

        catalog.OfferProductId = foundId;
        using HttpResponseMessage barcodeMatch = await SendCatalogAsync(client, HttpMethod.Get,
            $"/v1/catalog/barcode-search?barcode=123456789&{scope}", permission, ct);
        Assert.Equal(HttpStatusCode.OK, barcodeMatch.StatusCode);
        Assert.Equal(foundId, (await barcodeMatch.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid());
    }

    [Theory]
    [InlineData("GET", "brands/search?q=missing", "customer-catalog:read", 200)]
    [InlineData("GET", "intelligence/products/11111111-2222-3333-4444-555555555555", "authenticated", 404)]
    [InlineData("POST", "categories/by-ids", "authenticated", 200)]
    [InlineData("POST", "products/by-ids", "authenticated", 200)]
    [InlineData("POST", "admin/products/import", "products-import", 400)]
    public async Task Additional_routes_preserve_empty_or_error_status(string method, string route, string permission, int expected)
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        await using WebApplication app = await StartCatalogHttpAsync(catalog);
        using HttpClient client = app.GetTestClient();
        object? body = method == "POST" ? new { Ids = Array.Empty<Guid>(), ProductIds = Array.Empty<Guid>(),
            Csv = "unknown", IdempotencyKey = "invalid-import" } : null;
        using HttpResponseMessage response = await SendCatalogAsync(client, new HttpMethod(method), "/v1/catalog/" + route,
            permission, catalog.Token, body);
        Assert.Equal((HttpStatusCode)expected, response.StatusCode);
    }

    [Fact]
    public async Task Media_upload_public_read_and_temporary_delete_preserve_HTTP_contracts()
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        var uploaded = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var images = new HttpImageStore();
        await using WebApplication app = await StartCatalogHttpAsync(catalog, services =>
        {
            services.AddSingleton<OrderPro.Modules.Catalog.Application.Abstractions.Media.ICatalogImageStore>(images);
            services.AddSingleton(Stub<OrderPro.BuildingBlocks.Application.Storage.IStorageProvider>((method, args) => method.Name switch
            {
                "ResolveFolder" or "ToPublicPath" => args[0],
                "UploadAsync" => SaveTempAsync((Stream)args[1]!, catalog.Token),
                "DeleteAsync" => Task.FromResult(uploaded.Remove((string)args[0]!)),
                _ => throw new NotSupportedException(method.Name)
            }));
        });
        using HttpClient client = app.GetTestClient();
        CancellationToken ct = catalog.Token;
        const string permission = "catalog-media-upload";
        const string temp = "/v1/catalog/upload";
        const string media = "/v1/catalog/admin/media";
        byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAACklEQVR42mNgAAAAAgABSK+kcQAAAABJRU5ErkJggg==");

        using HttpResponseMessage invalidMedia = await SendCatalogAsync(client, HttpMethod.Post, media, permission, ct, new { });
        Assert.Equal(HttpStatusCode.BadRequest, invalidMedia.StatusCode);
        using HttpResponseMessage invalidUpload = await UploadAsync(temp, [1, 2, 3]);
        Assert.Equal(HttpStatusCode.BadRequest, invalidUpload.StatusCode);
        using HttpResponseMessage temporary = await UploadAsync(temp, png);
        Assert.Equal(HttpStatusCode.OK, temporary.StatusCode);
        Assert.Equal(png, uploaded["temp/product/sample.png"]);

        using HttpResponseMessage published = await UploadAsync(media, png);
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        using HttpResponseMessage publicImage = await client.GetAsync("/v1/catalog/media/sample.png", ct);
        Assert.Equal(HttpStatusCode.OK, publicImage.StatusCode);
        Assert.Equal("image/png", publicImage.Content.Headers.ContentType?.MediaType);
        Assert.Equal(png, await publicImage.Content.ReadAsByteArrayAsync(ct));
        using HttpResponseMessage missingImage = await client.GetAsync("/v1/catalog/media/missing.png", ct);
        Assert.Equal(HttpStatusCode.NotFound, missingImage.StatusCode);

        using HttpResponseMessage invalidDelete = await SendCatalogAsync(client, HttpMethod.Delete,
            temp + "?path=product/sample.png", permission, ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalidDelete.StatusCode);
        const string deletePath = temp + "?path=temp%2Fproduct%2Fsample.png";
        using HttpResponseMessage deleted = await SendCatalogAsync(client, HttpMethod.Delete, deletePath, permission, ct);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Empty(uploaded);
        using HttpResponseMessage missingTemp = await SendCatalogAsync(client, HttpMethod.Delete, deletePath, permission, ct);
        Assert.Equal(HttpStatusCode.NotFound, missingTemp.StatusCode);

        async Task<HttpResponseMessage> UploadAsync(string route, byte[] bytes)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, route);
            request.Headers.Add("X-Catalog-Test-Permission", permission);
            using var form = new MultipartFormDataContent();
            using var group = new StringContent("product");
            form.Add(group, "Group");
            using var file = new ByteArrayContent(bytes);
            form.Add(file, "file", "sample.png");
            request.Content = form;
            return await client.SendAsync(request, ct);
        }

        async Task<OrderPro.BuildingBlocks.Application.Storage.FileUploadResult> SaveTempAsync(Stream stream, CancellationToken token)
        {
            using var contents = new MemoryStream();
            await stream.CopyToAsync(contents, token);
            const string relativePath = "temp/product/sample.png";
            uploaded.Add(relativePath, contents.ToArray());
            return new(new Uri("http://localhost/" + relativePath), "sample.png", contents.Length, relativePath);
        }
    }

    private sealed class HttpImageStore : OrderPro.Modules.Catalog.Application.Abstractions.Media.ICatalogImageStore
    {
        private byte[]? _bytes;

        public Task<string> SaveAsync(byte[] content, string extension, CancellationToken cancellationToken)
        {
            _bytes = content;
            return Task.FromResult("sample" + extension);
        }

        public Stream? OpenRead(string fileName) =>
            fileName == "sample.png" && _bytes is not null ? new MemoryStream(_bytes, writable: false) : null;
    }

    [Fact]
    public async Task Admin_import_persists_a_valid_inactive_row_and_replays_without_duplication()
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        await using WebApplication app = await StartCatalogHttpAsync(catalog);
        using HttpClient client = app.GetTestClient();
        CancellationToken ct = catalog.Token;
        const string path = "/v1/catalog/admin/products/import";
        const string csv = """
            name,slug,sku,barcode,brand_name,description,unit,min_order_quantity,max_order_quantity,pack_size,pieces_per_carton,price,is_active,is_featured,sort_order
            Milk,milk,IMPORT-1,,,,piece,1,0,1,0,12,0,0,0
            Bread,bread,IMPORT-2,,,,piece,1,0,1,0,10,0,0,0
            """;
        var body = new { Csv = csv, IdempotencyKey = "import-valid" };
        using HttpResponseMessage imported = await SendCatalogAsync(client, HttpMethod.Post, path, "products-import", ct, body);
        Assert.Equal(HttpStatusCode.NoContent, imported.StatusCode);
        using HttpResponseMessage replay = await SendCatalogAsync(client, HttpMethod.Post, path, "products-import", ct, body);
        Assert.Equal(HttpStatusCode.NoContent, replay.StatusCode);
        using HttpResponseMessage conflict = await SendCatalogAsync(client, HttpMethod.Post, path, "products-import", ct,
            body with { Csv = csv.Replace("Milk", "Changed", StringComparison.Ordinal) });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        await catalog.ReadAsync(async db =>
        {
            Product[] products = await db.Set<Product>().OrderBy(product => product.Sku).ToArrayAsync(ct);
            Assert.Collection(products, product => Assert.Equal("IMPORT-1", product.Sku), product => Assert.Equal("IMPORT-2", product.Sku));
            Assert.All(products, product => Assert.False(product.IsActive));
            IdempotencyRecord receipt = await db.Set<IdempotencyRecord>().SingleAsync(ct);
            Assert.Equal((1, (Guid?)products[0].Id), (receipt.ResultVersion, receipt.ResourceId));
            Assert.Null(receipt.Result);
        });
    }

    [Fact]
    public async Task Storefront_public_api_requires_same_authenticated_actor_and_permission_and_reads_real_sql()
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        Guid id = (await catalog.SendAsync(catalog.ProductCommand("storefront-api") with { Barcode = "987654321" })).Value;
        await using WebApplication app = await StartCatalogHttpAsync(catalog);
        await using AsyncServiceScope serviceScope = app.Services.CreateAsyncScope();
        ICatalogStorefrontApi api = serviceScope.ServiceProvider.GetRequiredService<ICatalogStorefrontApi>();
        var scope = new CatalogStorefrontRequest(catalog.UserId, catalog.CustomerId, catalog.StoreId);
        IHttpContextAccessor accessor = serviceScope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        CancellationToken ct = catalog.Token;
        Assert.Equal(ErrorType.Unauthorized, (await api.GetProductAsync(scope, id, ct)).Error.Type);

        var context = new DefaultHttpContext { RequestServices = serviceScope.ServiceProvider };
        context.Request.Headers.Authorization = "Bearer synthetic-test-token";
        accessor.HttpContext = context;
        try
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", catalog.UserId.ToString())], "Test"));
            Assert.Equal(ErrorType.Forbidden, (await api.GetProductAsync(scope, id, ct)).Error.Type);
            context.User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim("sub", catalog.UserId.ToString()), new Claim("permission", "customer-catalog:read")], "Test"));
            Assert.Equal(ErrorType.Unauthorized, (await api.GetProductAsync(scope with { UserId = Guid.NewGuid() }, id, ct)).Error.Type);

            CatalogStorefrontCard card = (await api.GetProductAsync(scope, id, ct)).Value;
            Assert.Equal(id, card.Id);
            Assert.Equal("987654321", card.Barcode);
            Assert.Equal(id, Assert.Single((await api.GetByIdsAsync(scope, [id], ct)).Value).Id);
            Assert.Equal(ErrorType.NotFound, (await api.GetProductAsync(scope, Guid.NewGuid(), ct)).Error.Type);
            Assert.True((await api.SearchBrandsAsync(catalog.UserId, "missing", ct)).IsSuccess);
            context.User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim("sub", catalog.UserId.ToString()), new Claim("permission", "customer-catalog:read"),
                new Claim(VisitorStoreSessionContract.ActorClaim, Guid.NewGuid().ToString()),
                new Claim(VisitorStoreSessionContract.VisitClaim, Guid.NewGuid().ToString()),
                new Claim(VisitorStoreSessionContract.CustomerClaim, Guid.NewGuid().ToString()),
                new Claim(VisitorStoreSessionContract.StoreClaim, Guid.NewGuid().ToString())], "Test"));
            Assert.Equal(ErrorType.Forbidden, (await api.GetProductAsync(scope, id, ct)).Error.Type);
            Assert.Equal(ErrorType.Forbidden, (await api.GetByIdsAsync(scope, [id], ct)).Error.Type);
        }
        finally
        {
            accessor.HttpContext = null;
        }
    }
    private static object ResourceBody(string name, string key, string? rowVersion = null) =>
        new { Name = name, Title = name, Slug = "fixture-admin", Percent = 9, IsActive = true, DisplayType = "Standard",
            MaxProducts = 3, IdempotencyKey = key, RowVersion = rowVersion };

    private static async Task<WebApplication> StartCatalogHttpAsync(Scenario scenario, Action<IServiceCollection>? configure = null)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        foreach (ServiceDescriptor descriptor in scenario.Registrations)
        {
            builder.Services.Add(descriptor);
        }
        builder.Services.RemoveAll<IHostedService>();
        builder.Services.AddSingleton(Stub<IFieldSalesApi>((method, _) => throw new NotSupportedException(method.Name)));
        builder.Services.AddSingleton(Stub<OrderPro.Modules.Engagement.PublicApi.IEngagementPricingApi>((method, _) =>
            method.Name == nameof(OrderPro.Modules.Engagement.PublicApi.IEngagementPricingApi.TryPreviewProductPricesAsync)
                ? Task.FromResult(new OrderPro.Modules.Engagement.PublicApi.EngagementPricePreviewBatch(true, []))
                : throw new NotSupportedException(method.Name)));
        builder.Services.AddSingleton(Stub<IIdentityCategoryGrantApi>((method, _) => method.Name == nameof(IIdentityCategoryGrantApi.GetUserProductCategoryGrantAsync)
            ? Task.FromResult(OrderPro.BuildingBlocks.Domain.Result.Success(new IdentityProductCategoryGrant(false, [])))
            : throw new NotSupportedException(method.Name)));
        builder.Services.AddSingleton(Stub<IIdentityUserDirectoryApi>((method, _) => throw new NotSupportedException(method.Name)));
        builder.Services.AddSingleton(Stub<IOrderingMethodsApi>((method, _) => throw new NotSupportedException(method.Name)));
        builder.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, CatalogHttpAuthentication>("Test", null);
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton<IAuthorizationPolicyProvider, CatalogHttpPolicies>();

        configure?.Invoke(builder.Services);
        WebApplication app = builder.Build();
        try
        {
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapEndpoints(app.MapGroup("/v{version:apiVersion}")
                .WithApiVersionSet(app.NewApiVersionSet().HasApiVersion(new ApiVersion(1, 0)).Build()));
            await app.StartAsync(scenario.Token);
            return app;
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }

    private static async Task<HttpResponseMessage> SendCatalogAsync(HttpClient client, HttpMethod method,
        string path, string permission, CancellationToken ct, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-Catalog-Test-Permission", permission);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }
        return await client.SendAsync(request, ct);
    }

    private sealed class CatalogHttpPolicies(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
    {
        public override Task<AuthorizationPolicy?> GetPolicyAsync(string policyName) =>
            Task.FromResult<AuthorizationPolicy?>(new AuthorizationPolicyBuilder().RequireAuthenticatedUser()
                .RequireClaim("permission", policyName).Build());
    }

    private sealed class CatalogHttpAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Catalog-Test-Permission", out Microsoft.Extensions.Primitives.StringValues permission))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }
            var identity = new ClaimsIdentity([new Claim("permission", permission.ToString()),
                new Claim("sub", "11111111-2222-3333-4444-555555555555")], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
