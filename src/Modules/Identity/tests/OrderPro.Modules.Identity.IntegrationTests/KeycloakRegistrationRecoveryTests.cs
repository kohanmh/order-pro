using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Bootstrapper;

namespace OrderPro.Modules.Identity.IntegrationTests;

public sealed class KeycloakRegistrationRecoveryTests
{
    [Theory]
    [InlineData(false, "customer@example.test", true)]
    [InlineData(true, "customer@example.test", false)]
    [InlineData(false, "other@example.test", false)]
    public async Task Reuses_only_the_matching_disabled_identity(bool enabled, string email, bool recoverable)
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=fixture;User ID=fixture_read;Password=unused",
                ["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=fixture;User ID=fixture_write;Password=unused",
                ["Identity:KeyCloak:AdminUrl"] = "https://keycloak.example.test/admin/realms/test/",
                ["Identity:KeyCloak:TokenUrl"] = "https://keycloak.example.test/realms/test/",
                ["Identity:KeyCloak:ConfidentialClientId"] = "test",
                ["Identity:KeyCloak:ConfidentialClientSecret"] = "test"
            }).Build();
        var id = Guid.NewGuid();
        var services = new ServiceCollection();
        services.AddSingleton(configuration);
        services.AddSingleton<IRevokedSessionStore, UnusedRevokedSessions>();
        services.AddIdentityModule(configuration);
        services.AddHttpClient("KeyCloakClient").ConfigurePrimaryHttpMessageHandler(
            () => new KeycloakHandler(id, enabled, email));

        await using ServiceProvider provider = services.BuildServiceProvider();
        IIdentityProviderService identity = provider.GetRequiredService<IIdentityProviderService>();
        var user = new UserModel(Guid.NewGuid(), "09120000000", "customer@example.test",
            "unused-test-password", "First", "Last", EmailVerified: false, Enabled: false,
            RegistrationUsername: "customer-test-registration");
        Result<string> result = await identity.RegisterUserAsync(user, TestContext.Current.CancellationToken);

        Assert.Equal(recoverable, result.IsSuccess);
        if (recoverable)
        {
            Assert.Equal(id.ToString(), result.Value);
        }
        else
        {
            Assert.Equal(IdentityProviderErrors.EmailIsNotUnique, result.Error);
        }
    }

    private sealed class UnusedRevokedSessions : IRevokedSessionStore
    {
        public Task RevokeSessionAsync(string sessionId, TimeSpan duration, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task RevokeTokenAsync(string tokenId, TimeSpan duration, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> IsSessionRevokedAsync(string sessionId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> IsTokenRevokedAsync(string tokenId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class KeycloakHandler(Guid id, bool enabled, string email) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/token", StringComparison.Ordinal))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { access_token = "test", expires_in = 120 })
                });
            }

            Assert.Equal("/admin/realms/test/users", path);
            if (request.Method == HttpMethod.Post)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict));
            }

            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("?username=customer-test-registration&exact=true&max=2", request.RequestUri.Query);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new[] { new { id, username = "customer-test-registration", enabled, email } })
            });
        }
    }
}
