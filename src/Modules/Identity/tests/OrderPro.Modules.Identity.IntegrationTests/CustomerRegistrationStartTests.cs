using System.Reflection;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Abstractions.Otps;
using OrderPro.Modules.Identity.Application.Abstractions.Security;
using OrderPro.Modules.Identity.Application.Otps.Commands.RequestOtp;
using OrderPro.Modules.Identity.Application.Otps.Commands.StartCustomerRegistration;
using OrderPro.Modules.Identity.Domain.Otps;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.IntegrationTests;

public sealed class CustomerRegistrationStartTests
{
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    public async Task Only_a_match_provisions_pending_identity_and_sends_registration_otp(bool matches, bool unavailable, bool retrySave)
    {
        List<string> steps = [];
        int attempts = 0;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication([typeof(StartCustomerRegistrationCommand).Assembly]);
        services.AddSingleton<IDateTimeProvider, FixedClock>();
        services.AddSingleton<IOtpSettings, OtpSettings>();
        services.AddSingleton(Stub<IEncryptionService>((method, _) =>
            method == nameof(IEncryptionService.Encrypt) ? "encrypted" : throw new InvalidOperationException(method)));
        services.AddSingleton(Stub<IUserRepository>((method, args) =>
        {
            switch (method)
            {
                case nameof(IUserRepository.GetByMobileAsync):
                    return Task.FromResult<User?>(null);
                case nameof(IUserRepository.IsEmailTakenAsync):
                    return Task.FromResult(false);
                case nameof(IUserRepository.Insert):
                    User user = Assert.IsType<User>(args[0]);
                    Assert.Equal(UserStatus.PendingCustomerMobileVerification, user.Status);
                    Assert.Empty(user.Roles);
                    steps.Add("insert");
                    return null;
                default:
                    throw new InvalidOperationException(method);
            }
        }));
        services.AddSingleton(Stub<IShahkarVerifier>((method, _) =>
        {
            Assert.Equal(nameof(IShahkarVerifier.VerifyAsync), method);
            steps.Add("shahkar");
            return Task.FromResult(unavailable
                ? Result.Failure<bool>(Error.Problem("Shahkar.Unavailable", "Unavailable"))
                : Result.Success(matches));
        }));
        services.AddSingleton(Stub<IIdentityProviderService>((method, args) =>
        {
            Assert.Equal(nameof(IIdentityProviderService.RegisterUserAsync), method);
            UserModel user = Assert.IsType<UserModel>(args[0]);
            Assert.False(user.Enabled);
            Assert.StartsWith("customer-", user.RegistrationUsername);
            steps.Add("keycloak");
            return Task.FromResult(Result.Success(Guid.NewGuid().ToString()));
        }));
        services.AddSingleton(Stub<IUnitOfWork>((method, args) =>
        {
            Assert.Equal(nameof(IUnitOfWork.ExecuteRegistrationAsync), method);
            return SaveAsync(
                Assert.IsType<Func<CancellationToken, Task<Result>>>(args[0]),
                Assert.IsType<CancellationToken>(args[1]));
        }));
        async Task<Result> SaveAsync(Func<CancellationToken, Task<Result>> action, CancellationToken token)
        {
            Result result = await action(token);
            steps.Add("save");
            return ++attempts == 1 && retrySave
                ? Result.Failure(UserErrors.RegistrationPersistenceConflict)
                : result;
        }
        services.AddSingleton<IRequestHandler<RequestOtpCommand, Result<RequestOtpResponse>>>(new RecordOtp(steps));

        await using ServiceProvider provider = services.BuildServiceProvider();
        Result<RequestOtpResponse> result = await provider.GetRequiredService<ISender>().Send(
            new StartCustomerRegistrationCommand("09120000000", "0000000000", "First", "Last", "user@example.test", "127.0.0.1"),
            TestContext.Current.CancellationToken);

        Assert.Equal(matches && !unavailable, result.IsSuccess);
        if (result.IsSuccess)
        {
            string[] expected = retrySave
                ? ["shahkar", "keycloak", "insert", "save", "insert", "save", "otp"]
                : ["shahkar", "keycloak", "insert", "save", "otp"];
            Assert.Equal(expected, steps);
        }
        else
        {
            Assert.Equal(["shahkar"], steps);
            Assert.Equal(unavailable ? "Shahkar.Unavailable" : "Registration.ShahkarMismatch", result.Error.Code);
        }
    }

    private static T Stub<T>(Func<string, object?[], object?> invoke) where T : class
    {
        T instance = DispatchProxy.Create<T, Collaborator>();
        ((Collaborator)(object)instance).InvokeMethod = invoke;
        return instance;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance", "CA1852", Justification = "DispatchProxy generates a derived type at runtime.")]
    internal class Collaborator : DispatchProxy
    {
        public Func<string, object?[], object?> InvokeMethod { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            InvokeMethod(targetMethod!.Name, args ?? []);
    }

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow { get; } = new(2026, 12, 13, 0, 0, 0, DateTimeKind.Utc);
        public DateTime Now => UtcNow;
    }

    private sealed class OtpSettings : IOtpSettings
    {
        public OtpOptions Current { get; } = new() { Pepper = "test-only" };
    }

    private sealed class RecordOtp(List<string> steps) : IRequestHandler<RequestOtpCommand, Result<RequestOtpResponse>>
    {
        public Task<Result<RequestOtpResponse>> Handle(RequestOtpCommand request, CancellationToken cancellationToken)
        {
            Assert.Equal(OtpPurpose.CustomerRegistration, request.Purpose);
            steps.Add("otp");
            return Task.FromResult(Result.Success(new RequestOtpResponse("sent", 120, 6)));
        }
    }
}
