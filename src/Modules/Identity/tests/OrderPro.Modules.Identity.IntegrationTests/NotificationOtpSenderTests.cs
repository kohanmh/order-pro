using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Otps;
using OrderPro.Modules.Identity.Bootstrapper;
using OrderPro.Modules.Notification.PublicApi;

namespace OrderPro.Modules.Identity.IntegrationTests;

public sealed class NotificationOtpSenderTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Otp_sender_calls_notification_public_api_once_without_http_configuration(bool accepted)
    {
        var notification = new RecordingNotificationApi(accepted);
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=fixture;User ID=fixture_read;Password=unused",
            ["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=fixture;User ID=fixture_write;Password=unused"
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddIdentityModule(configuration);
        services.AddSingleton<INotificationApi>(notification);
        await using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        IOtpSmsSender sender = scope.ServiceProvider.GetRequiredService<IOtpSmsSender>();

        Result result = await sender.SendAsync(["09123456789"], "123456", "synthetic-key", TestContext.Current.CancellationToken);

        Assert.Equal(accepted, result.IsSuccess);
        Assert.Equal(1, notification.Calls);
        Assert.Equal(["09123456789"], notification.Mobiles);
        Assert.Equal("123456", notification.Code);
        Assert.Equal("synthetic-key", notification.IdempotencyKey);
        if (!accepted)
        {
            Assert.Equal("Otp.SmsUnavailable", result.Error.Code);
        }
    }

    private sealed class RecordingNotificationApi(bool accepted) : INotificationApi
    {
        public int Calls { get; private set; }
        public IReadOnlyCollection<string>? Mobiles { get; private set; }
        public string? Code { get; private set; }
        public string? IdempotencyKey { get; private set; }

        public Task<Result<int>> EnqueueOtpAsync(IReadOnlyCollection<string> mobiles, string code, string idempotencyKey,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            Mobiles = mobiles;
            Code = code;
            IdempotencyKey = idempotencyKey;
            return Task.FromResult(accepted ? Result.Success(1) : Result.Failure<int>(Error.Problem("Notification.Rejected", "synthetic")));
        }
    }
}
