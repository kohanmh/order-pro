using OrderPro.Modules.MarketingIntel.Bootstrapper;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.FieldSales.Bootstrapper;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.MarketingIntel.Infrastructure;
using OrderPro.Modules.SalesAi.Infrastructure;
using FieldDirectory = OrderPro.Modules.FieldSales.Application.Abstractions.Identity.IUserDirectoryClient;
using MarketingDirectory = OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity.IUserDirectoryClient;
using SalesDirectory = OrderPro.Modules.SalesAi.Application.Abstractions.Identity.IUserDirectoryClient;
using MarketingSettings = OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity.IRuntimeSettingsClient;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class IdentityPublicApiConsumerTests
{
    [Fact]
    public async Task Former_http_directory_adapters_use_typed_api_and_preserve_auth_gate()
    {
        using var config = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=fixture;User ID=writer;Password=unused",
            ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=fixture;User ID=reader;Password=unused",
            ["SalesAi:Ordering:BaseUrl"] = "http://127.0.0.1:1/",
            ["SalesAi:MarketingIntel:BaseUrl"] = "http://127.0.0.1:1/"
        };
        IServiceCollection services = new ServiceCollection().AddLogging();
        services.AddFieldSalesModule(config);
        services.AddMarketingIntelModule(config);
        services.AddSalesAiModule(config);
        var directory = new DirectoryStub();
        services.AddSingleton<IIdentityUserDirectoryApi>(directory);
        using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        IServiceProvider sp = scope.ServiceProvider;
        FieldDirectory field = sp.GetRequiredService<FieldDirectory>();
        MarketingDirectory marketing = sp.GetRequiredService<MarketingDirectory>();
        SalesDirectory sales = sp.GetRequiredService<SalesDirectory>();
        IHttpContextAccessor context = sp.GetRequiredService<IHttpContextAccessor>();
        CancellationToken ct = TestContext.Current.CancellationToken;
        var userId = Guid.NewGuid();

        context.HttpContext = new DefaultHttpContext();
        try
        {
            Assert.Empty(await field.GetUserNamesAsync([userId], "fixture-token", ct));
            Assert.Empty(await marketing.GetUserNamesAsync([userId], ct));
            Assert.Empty(await sales.GetUserNamesAsync([userId], ct));
            Assert.Equal(0, directory.Calls);

            context.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "fixture"));
            context.HttpContext.Request.Headers.Authorization = "Bearer fixture-token";
            Assert.Empty(await field.GetUserNamesAsync([userId], "", ct));
            Assert.Equal("Fixture Person", (await field.GetUserNamesAsync([userId, Guid.Empty, userId], "fixture-token", ct))[userId]);
            Assert.Equal("Fixture Person", (await marketing.GetUserNamesAsync([userId, userId], ct))[userId]);
            Assert.Equal("Fixture Person", (await sales.GetUserNamesAsync([Guid.Empty, userId], ct))[userId]);
            Assert.Equal(3, directory.Calls);
            Assert.Equal(5, await sp.GetRequiredService<MarketingSettings>().GetIntAsync("MARKETING_WEBHOOK_TIMEOUT", 5, ct));
        }
        finally
        {
            context.HttpContext = null;
        }
    }

    private sealed class DirectoryStub : IIdentityUserDirectoryApi
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyDictionary<Guid, IdentityUserLookup>> GetUsersByIdsAsync(
            IReadOnlyList<Guid> userIds, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            Guid userId = Assert.Single(userIds);
            return Task.FromResult<IReadOnlyDictionary<Guid, IdentityUserLookup>>(
                new Dictionary<Guid, IdentityUserLookup> { [userId] = new(userId, "Fixture", "Person", "") });
        }
    }
}