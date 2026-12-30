using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Asp.Versioning;
using Asp.Versioning.Builder;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using OrderPro.Modules.Catalog.Application.Abstractions.Media;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MediatR;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Catalog.Bootstrapper;

namespace OrderPro.Modules.Catalog.ContractTests;

public sealed class CatalogEndpointSurfaceTests
{
[Fact]
    public async Task Registered_routes_preserve_methods_v1_and_their_HTTP_authorization_boundaries()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=surface;User ID=fixture_read;Password=unused";
        builder.Configuration["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=surface;Integrated Security=true";
        builder.Services.AddCatalogModule(builder.Configuration);
        builder.Services.RemoveAll<IHostedService>();
        builder.Services.AddSingleton<ICatalogImageStore, MissingImageStore>();
        builder.Services.AddSingleton<OrderPro.Modules.Pricing.PublicApi.IPricingQueryApi>(_ => throw new InvalidOperationException());
        builder.Services.AddSingleton<OrderPro.BuildingBlocks.Application.Storage.IStorageProvider>(_ => throw new InvalidOperationException());
        builder.Services.AddSingleton<OrderPro.Modules.FieldSales.PublicApi.IFieldSalesApi>(_ => throw new InvalidOperationException());

        builder.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, SurfaceAuthentication>("Test", null);
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton<IAuthorizationPolicyProvider, SurfacePolicies>();
        builder.Services.AddSingleton<ISender>(_ => throw new InvalidOperationException("This request should stop at the HTTP contract boundary."));
        builder.Services.AddSingleton<ICacheService>(_ => throw new InvalidOperationException("This request should stop at the HTTP contract boundary."));

        await using WebApplication app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        ApiVersionSet versions = app.NewApiVersionSet().HasApiVersion(new ApiVersion(1, 0)).ReportApiVersions().Build();
        app.MapEndpoints(app.MapGroup("/v{version:apiVersion}").WithApiVersionSet(versions));
        await app.StartAsync(ct);

        RouteEndpoint[] routes = [.. ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()];
        string[] observed = [.. routes.Select(Describe).Order(StringComparer.Ordinal)];
        Assert.Equal(await File.ReadAllLinesAsync(Path.Combine(AppContext.BaseDirectory, "catalog-http-contract.txt"), ct), observed);

        using HttpClient client = app.GetTestClient();
        foreach (RouteEndpoint endpoint in routes)
        {
            if (endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            {
                using HttpResponseMessage response = await client.GetAsync(RenderPath(endpoint.RoutePattern), ct);
                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
                continue;
            }

            IReadOnlyList<IAuthorizeData> permissions = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
            Assert.NotEmpty(permissions);
            foreach (string method in endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods)
            {
                string path = RenderPath(endpoint.RoutePattern);
                using var anonymous = new HttpRequestMessage(new HttpMethod(method), path);
                using HttpResponseMessage challenge = await client.SendAsync(anonymous, ct);
                Assert.True(challenge.StatusCode == HttpStatusCode.Unauthorized, $"{method} {path}: {challenge.StatusCode}");

                if (permissions.Any(permission => !string.IsNullOrEmpty(permission.Policy)))
                {
                    using var unprivileged = new HttpRequestMessage(new HttpMethod(method), path);
                    unprivileged.Headers.Add("X-Catalog-Test-User", "member");
                    using HttpResponseMessage forbidden = await client.SendAsync(unprivileged, ct);
                    Assert.True(forbidden.StatusCode == HttpStatusCode.Forbidden, $"{method} {path}: {forbidden.StatusCode}");
                }
            }
        }
    }

    private static string Describe(RouteEndpoint endpoint)
    {
        string methods = string.Join(",", endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Order(StringComparer.Ordinal));
        ApiVersionMetadata? api = endpoint.Metadata.GetMetadata<ApiVersionMetadata>();
        string versions = api switch
        {
            null => "missing",
            { IsApiVersionNeutral: true } => "neutral",
            _ => string.Join(",", api.Map(ApiVersionMapping.Implicit).DeclaredApiVersions
                .Union(api.Map(ApiVersionMapping.Explicit).DeclaredApiVersions).Select(version => version.ToString()))
        };
        IReadOnlyList<IAuthorizeData> permissions = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
        string authorization = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null ? "anonymous" :
            string.Join(",", permissions.Select(permission => permission.Policy ?? "authenticated").Distinct().Order(StringComparer.Ordinal));
        return $"{methods} {endpoint.RoutePattern.RawText} | {versions} | {authorization}";
    }

    private static string RenderPath(RoutePattern pattern) =>
        "/" + string.Join("/", pattern.PathSegments.Select(segment => string.Concat(segment.Parts.Select(RenderPart))));

    private static string RenderPart(RoutePatternPart part) => part switch
    {
        RoutePatternLiteralPart literal => literal.Content,
        RoutePatternSeparatorPart separator => separator.Content,
        RoutePatternParameterPart { Name: "version" } => "1",
        RoutePatternParameterPart parameter when parameter.ParameterPolicies.Any(policy => policy.Content == "int") => "1",
        RoutePatternParameterPart parameter when parameter.ParameterPolicies.Any(policy => policy.Content == "guid") =>
            "11111111-2222-3333-4444-555555555555",
        RoutePatternParameterPart => "fixture",
        _ => throw new InvalidOperationException($"Unexpected route part {part.GetType().Name}")
    };

    private sealed class MissingImageStore : ICatalogImageStore
    {
        public Task<string> SaveAsync(byte[] content, string extension, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Stream? OpenRead(string fileName) => null;
    }

    private sealed class SurfacePolicies(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
    {
        public override Task<AuthorizationPolicy?> GetPolicyAsync(string policyName) =>
            Task.FromResult<AuthorizationPolicy?>(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser().RequireClaim("permission", policyName).Build());
    }

    private sealed class SurfaceAuthentication(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.ContainsKey("X-Catalog-Test-User"))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity([new Claim("sub", "11111111-2222-3333-4444-555555555555")], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
