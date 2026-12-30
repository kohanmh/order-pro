using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.AdjustCustomerCredit;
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
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MediatR;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Customers.Presentation.Me;

namespace OrderPro.Modules.Customers.ContractTests;

public sealed class CustomersEndpointSurfaceTests
{
    private static readonly string[] Policies =
    [
        "customers-read", "customers-manage", "customers-credit", "customers-access", "customers-geography",
        "customers-master-data", "customers-import", "customers-export", "customer-profile:read", "intelligence-read"
    ];

    [Fact]
    public async Task Registered_routes_preserve_methods_v1_and_their_HTTP_authorization_boundaries()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddEndpoints(typeof(NeshanStoreMap).Assembly);
        builder.Services.AddApiVersioning();
        builder.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, SurfaceAuthentication>("Test", null);
        builder.Services.AddAuthorization(options =>
        {
            foreach (string policy in Policies)
            {
                options.AddPolicy(policy, policyBuilder => policyBuilder.RequireClaim("permission", policy));
            }
        });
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
        Assert.Equal(await File.ReadAllLinesAsync(Path.Combine(AppContext.BaseDirectory, "customers-http-contract.txt"), ct), observed);

        using HttpClient client = app.GetTestClient();
        foreach (RouteEndpoint endpoint in routes)
        {
            if (endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            {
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
                    unprivileged.Headers.Add("X-Customers-Test-User", "member");
                    using HttpResponseMessage forbidden = await client.SendAsync(unprivileged, ct);
                    Assert.True(forbidden.StatusCode == HttpStatusCode.Forbidden, $"{method} {path}: {forbidden.StatusCode}");
                }
            }
        }
    }

    [Fact]
    public async Task Credit_endpoint_preserves_validation_problem_and_does_not_invoke_handler_for_invalid_key()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddEndpoints(typeof(NeshanStoreMap).Assembly);
        builder.Services.AddApiVersioning();
        builder.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, SurfaceAuthentication>("Test", null);
        builder.Services.AddAuthorization(options => options.AddPolicy("customers-credit", policy => policy.RequireClaim("permission", "customers-credit")));
        builder.Services.AddApplication([typeof(AdjustCustomerCreditCommand).Assembly]);
        builder.Services.RemoveAll<IRequestHandler<AdjustCustomerCreditCommand, Result>>();
        var handler = new CreditHandler();
        builder.Services.AddSingleton<IRequestHandler<AdjustCustomerCreditCommand, Result>>(handler);
        builder.Services.AddSingleton<ICacheService>(_ => throw new InvalidOperationException("Not needed for credit."));
        await using WebApplication app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        ApiVersionSet versions = app.NewApiVersionSet().HasApiVersion(new ApiVersion(1, 0)).ReportApiVersions().Build();
        app.MapEndpoints(app.MapGroup("/v{version:apiVersion}").WithApiVersionSet(versions));
        await app.StartAsync(ct);
        using HttpClient client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("X-Customers-Test-User", "credit");
        const string path = "/v1/customers/11111111-2222-3333-4444-555555555555/credit-adjustments";
        foreach ((string? key, string code) in new (string?, string)[] { (null, "NotEmptyValidator"), ("  ", "NotEmptyValidator"), (new string('x', 161), "MaximumLengthValidator") })
        {
            using HttpResponseMessage response = await client.PostAsJsonAsync(path, new { TargetBalance = 25, Description = "fixture", IdempotencyKey = key }, ct);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            Assert.Equal("General.Validation", body.RootElement.GetProperty("title").GetString());
            JsonElement error = Assert.Single(body.RootElement.GetProperty("errors").EnumerateArray());
            Assert.Equal(code, error.GetProperty("code").GetString());
            Assert.Equal(0, handler.Calls);
        }
        using HttpResponseMessage success = await client.PostAsJsonAsync(path, new { TargetBalance = 25, Description = "fixture", IdempotencyKey = "  Key  " }, ct);
        Assert.Equal(HttpStatusCode.NoContent, success.StatusCode);
        Assert.Equal(1, handler.Calls);
        Assert.Equal("  Key  ", handler.LastKey);
    }

    private sealed class CreditHandler : IRequestHandler<AdjustCustomerCreditCommand, Result>
    {
        public int Calls { get; private set; }
        public string? LastKey { get; private set; }
        public Task<Result> Handle(AdjustCustomerCreditCommand request, CancellationToken cancellationToken)
        {
            Calls++;
            LastKey = request.IdempotencyKey;
            return Task.FromResult(Result.Success());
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

    private sealed class SurfaceAuthentication(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Customers-Test-User", out Microsoft.Extensions.Primitives.StringValues user))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity([new Claim("sub", "11111111-2222-3333-4444-555555555555")], Scheme.Name);
            if (user == "credit")
            {
                identity.AddClaim(new Claim("permission", "customers-credit"));
            }
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
