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
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.Application.Otps.Commands.RequestOtp;
using OrderPro.Modules.Identity.Application.Otps.Commands.StartCustomerRegistration;
using OrderPro.Modules.Identity.Application.Otps.Commands.VerifyOtp;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;
using OrderPro.Modules.Identity.Domain.Otps;
using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.IntegrationTests;

public sealed class CustomerRegistrationStartTests
{
    private static readonly Guid VerificationId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Valid_inquiry_provisions_pending_identity_and_sends_registration_otp(bool retrySave)
    {
        List<string> steps = [];
        int attempts = 0;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication([typeof(StartCustomerRegistrationCommand).Assembly]);
        services.AddSingleton<IDateTimeProvider, FixedClock>();
        services.AddSingleton<IOtpSettings, OtpSettings>();
        services.AddSingleton<ICustomerRegistrationSettings, RegistrationSettings>();
        services.AddSingleton(InquiryStore(CreateInquiry()));
        services.AddSingleton(Stub<IEncryptionService>((method, _) =>
            method == nameof(IEncryptionService.Encrypt) ? "encrypted" : throw new InvalidOperationException(method)));
        services.AddSingleton(Stub<IUserCommandRepository>((method, args) =>
        {
            switch (method)
            {
                case nameof(IUserCommandRepository.GetByMobileAsync):
                    return Task.FromResult<User?>(null);
                case nameof(IUserCommandRepository.IsEmailTakenAsync):
                    Assert.Equal("09120000000@gpa-customer.com", args[0]);
                    return Task.FromResult(false);
                case nameof(IUserCommandRepository.Add):
                    User user = Assert.IsType<User>(args[0]);
                    Assert.Equal(UserStatus.PendingCustomerMobileVerification, user.Status);
                    Assert.Equal("Ali", user.FirstName);
                    Assert.Equal("Rezaei", user.LastName);
                    Assert.Equal("09120000000@gpa-customer.com", user.Email);
                    Assert.Equal("09120000000@gpa-customer.com", user.Username);
                    Assert.Empty(user.Roles);
                    steps.Add("insert");
                    return null;
                default:
                    throw new InvalidOperationException(method);
            }
        }));
        services.AddSingleton(Stub<IShahkarVerifier>((method, _) => throw new InvalidOperationException(method)));
        services.AddSingleton(Stub<IIdentityProviderService>((method, args) =>
        {
            Assert.Equal(nameof(IIdentityProviderService.RegisterUserAsync), method);
            UserModel user = Assert.IsType<UserModel>(args[0]);
            Assert.False(user.Enabled);
            Assert.Equal("Ali", user.FirstName);
            Assert.Equal("Rezaei", user.LastName);
            Assert.Equal("09120000000@gpa-customer.com", user.Email);
            Assert.Equal("09120000000@gpa-customer.com", user.RegistrationUsername);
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
            new StartCustomerRegistrationCommand("09120000000", "0000000000", VerificationId.ToString(), "127.0.0.1"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        string[] expected = retrySave
            ? ["keycloak", "insert", "save", "insert", "save", "otp"]
            : ["keycloak", "insert", "save", "otp"];
        Assert.Equal(expected, steps);
    }

    [Fact]
    public async Task Start_without_inquiry_is_rejected()
    {
        ServiceCollection services = BaseServices();
        services.AddSingleton(InquiryStore(null));
        services.AddSingleton(Stub<IUserCommandRepository>((method, _) =>
        {
            if (method == nameof(IUserCommandRepository.GetByMobileAsync))
            {
                return Task.FromResult<User?>(null);
            }
            else if (method == nameof(IUserCommandRepository.IsEmailTakenAsync))
            {
                return Task.FromResult(false);
            }
            else
            {
                throw new InvalidOperationException(method);
            }
        }));
        services.AddSingleton(Stub<IShahkarVerifier>((method, _) => throw new InvalidOperationException(method)));
        services.AddSingleton(Stub<IIdentityProviderService>((method, _) => throw new InvalidOperationException(method)));
        services.AddSingleton(Stub<IEncryptionService>((method, _) => throw new InvalidOperationException(method)));
        services.AddSingleton(Stub<IUnitOfWork>((method, _) => throw new InvalidOperationException(method)));
        services.AddSingleton<IRequestHandler<RequestOtpCommand, Result<RequestOtpResponse>>>(new RecordOtp([]));

        await using ServiceProvider provider = services.BuildServiceProvider();
        Result<RequestOtpResponse> result = await provider.GetRequiredService<ISender>().Send(
            new StartCustomerRegistrationCommand("09120000000", "0000000000", VerificationId.ToString(), "127.0.0.1"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("Registration.InquiryRequired", result.Error.Code);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Starting_again_reuses_pending_registration_and_rejects_an_existing_account(bool pending)
    {
        var clock = new FixedClock();
        const string mobile = "09120000000";
        const string nationalCode = "0000000000";
        var user = User.CreatePendingCustomer(Guid.NewGuid(), "First", "Last", "09120000000@gpa-customer.com", mobile,
            "encrypted", OtpCodeHasher.Hash("test-only", $"customer-registration:{mobile}:{nationalCode}"), clock.UtcNow.AddHours(1), clock.UtcNow,
            "09120000000@gpa-customer.com");
        if (!pending)
        {
            Assert.True(user.ConfirmCustomerMobile(mobile, nationalCode, user.RegistrationProof!, CustomerRole(clock.UtcNow), clock.UtcNow).IsSuccess);
        }

        List<string> steps = [];
        ServiceCollection services = BaseServices();
        services.AddSingleton(InquiryStore(null));
        services.AddSingleton(Stub<IUserCommandRepository>((method, _) => method == nameof(IUserCommandRepository.GetByMobileAsync)
            ? Task.FromResult<User?>(user) : throw new InvalidOperationException(method)));
        services.AddSingleton(Stub<IShahkarVerifier>((method, _) => throw new InvalidOperationException(method)));
        services.AddSingleton(Stub<IIdentityProviderService>((method, _) => throw new InvalidOperationException(method)));
        services.AddSingleton(Stub<IEncryptionService>((method, _) => throw new InvalidOperationException(method)));
        services.AddSingleton(Stub<IUnitOfWork>((method, _) => throw new InvalidOperationException(method)));
        services.AddSingleton<IRequestHandler<RequestOtpCommand, Result<RequestOtpResponse>>>(new RecordOtp(steps));

        await using ServiceProvider provider = services.BuildServiceProvider();
        ISender sender = provider.GetRequiredService<ISender>();
        var command = new StartCustomerRegistrationCommand(mobile, nationalCode, VerificationId.ToString(), "127.0.0.1");
        Result<RequestOtpResponse> first = await sender.Send(command, TestContext.Current.CancellationToken);
        Result<RequestOtpResponse> second = await sender.Send(command, TestContext.Current.CancellationToken);
        Assert.Equal(pending, first.IsSuccess);
        Assert.Equal(first.IsSuccess, second.IsSuccess);
        Assert.Equal(pending ? ["otp", "otp"] : [], steps);
        if (!pending)
        {
            Assert.Equal("Registration.MobileUnavailable", first.Error.Code);
        }
    }

    [Theory]
    [InlineData(false, false, "123456", true)]
    [InlineData(true, false, "123456", true)]
    [InlineData(true, false, "123450", false)]
    [InlineData(true, true, "123456", false)]
    public async Task Otp_must_be_current_and_match_before_login_or_activation(bool registration, bool expired, string code, bool succeeds)
    {
        var clock = new FixedClock();
        const string mobile = "09120000000";
        const string nationalCode = "0000000000";
        const string pepper = "test-only";
        var user = User.CreatePendingCustomer(Guid.NewGuid(), "First", "Last", "09120000000@gpa-customer.com", mobile,
            "encrypted", OtpCodeHasher.Hash(pepper, $"customer-registration:{mobile}:{nationalCode}"), clock.UtcNow.AddHours(1), clock.UtcNow,
            "09120000000@gpa-customer.com");
        Role role = CustomerRole(clock.UtcNow);
        if (!registration)
        {
            Assert.True(user.ConfirmCustomerMobile(mobile, nationalCode, user.RegistrationProof!, role, clock.UtcNow).IsSuccess);
        }

        OtpPurpose purpose = registration ? OtpPurpose.CustomerRegistration : OtpPurpose.Login;
        string hash = OtpCodeHasher.Hash(pepper, "123456");
        var challenge = OtpCode.Issue(mobile, hash, clock.UtcNow.AddMinutes(-2), clock.UtcNow.AddMinutes(expired ? -1 : 1), purpose);
        List<string> steps = [];
        ServiceCollection services = BaseServices();
        services.AddSingleton(InquiryStore(null));
        services.AddSingleton<IRuntimeSettingReader, BaselineSettings>();
        services.AddSingleton(Stub<IUserCommandRepository>((method, _) => method == nameof(IUserCommandRepository.GetByMobileAsync)
            ? Task.FromResult<User?>(user) : throw new InvalidOperationException(method)));
        services.AddSingleton(Stub<IOtpCommandRepository>((method, args) => method switch
        {
            nameof(IOtpCommandRepository.GetCurrentAsync) or nameof(IOtpCommandRepository.GetCurrentRegistrationAsync) => Task.FromResult<OtpCode?>(expired ? null : challenge),
            nameof(IOtpCommandRepository.ConsumeAsync) => Task.FromResult(string.Equals(args[1] as string, hash, StringComparison.Ordinal) ? 1 : 0),
            nameof(IOtpCommandRepository.InsertAttempt) => null,
            nameof(IOtpCommandRepository.CountAttemptsAsync) => Task.FromResult(0),
            _ => throw new InvalidOperationException(method)
        }));
        services.AddSingleton(Stub<IUnitOfWork>((method, args) => method switch
        {
            nameof(IUnitOfWork.SaveChangesAsync) => Task.FromResult(1),
            nameof(IUnitOfWork.ExecuteRegistrationAsync) => ((Func<CancellationToken, Task<Result>>)args[0]!)((CancellationToken)args[1]!),
            _ => throw new InvalidOperationException(method)
        }));
        services.AddSingleton(Stub<IRoleCommandRepository>((method, _) => method == nameof(IRoleCommandRepository.GetByIdAsync)
            ? Task.FromResult<Role?>(role) : throw new InvalidOperationException(method)));
        services.AddSingleton(Stub<IIdentityProviderService>((method, _) =>
        {
            steps.Add(method);
            return method switch
            {
                nameof(IIdentityProviderService.EnableRegisteredCustomerAsync) => Task.FromResult(Result.Success()),
                nameof(IIdentityProviderService.LoginUserAsync) => Task.FromResult(Result.Success(new UserLoginResponse("access", "refresh", 60, "Bearer"))),
                _ => throw new InvalidOperationException(method)
            };
        }));
        services.AddSingleton(Stub<IEncryptionService>((method, _) => method == nameof(IEncryptionService.Decrypt)
            ? "test-password" : throw new InvalidOperationException(method)));
        services.AddSingleton(Stub<IHashingService>((method, _) => method == nameof(IHashingService.Hash)
            ? "test-hash" : throw new InvalidOperationException(method)));
        services.AddSingleton(Stub<ISessionCommandRepository>((method, _) => method == nameof(ISessionCommandRepository.Add)
            ? null : throw new InvalidOperationException(method)));
        services.AddSingleton(Stub<ISessionCache>((_, _) => Task.CompletedTask));
        services.AddSingleton(Stub<ICustomerDirectoryApi>((method, args) =>
        {
            Assert.Equal(nameof(ICustomerDirectoryApi.EnsureRegisteredCustomerAsync), method);
            Assert.Equal(user.Id, args[0]);
            Assert.Equal(user.FirstName, args[1]);
            Assert.Equal(user.LastName, args[2]);
            Assert.Equal(mobile, args[3]);
            Assert.Equal(nationalCode, args[4]);
            steps.Add(method);
            return Task.FromResult(Result.Success());
        }));

        await using ServiceProvider provider = services.BuildServiceProvider();
        Result<VerifyOtpResponse> result = await provider.GetRequiredService<ISender>().Send(
            new VerifyOtpCommand("customer", mobile, code, null, null, "127.0.0.1", "test", purpose, registration ? nationalCode : null),
            TestContext.Current.CancellationToken);

        Assert.Equal(succeeds, result.IsSuccess);
        if (succeeds)
        {
            Assert.Equal("access", result.Value.Tokens?.AccessToken);
            Assert.True(user.MobileVerified);
            Assert.Equal(UserStatus.Active, user.Status);
            Assert.Equal(registration
                ? [nameof(IIdentityProviderService.EnableRegisteredCustomerAsync), nameof(ICustomerDirectoryApi.EnsureRegisteredCustomerAsync), nameof(IIdentityProviderService.LoginUserAsync)]
                : [nameof(IIdentityProviderService.LoginUserAsync)], steps);
        }
        else
        {
            Assert.Equal(OtpErrors.CodeInvalid.Code, result.Error.Code);
            Assert.Equal(UserStatus.PendingCustomerMobileVerification, user.Status);
            Assert.Empty(steps);
        }
    }

    private static CustomerRegistrationInquiryRecord CreateInquiry() =>
        new(
            VerificationId,
            "09120000000",
            "0000000000",
            "1370/05/15",
            "Ali",
            "Rezaei",
            "مرد",
            "Hassan",
            "12345",
            new FixedClock().UtcNow.AddMinutes(30));

    private static ICustomerRegistrationInquiryStore InquiryStore(CustomerRegistrationInquiryRecord? record) =>
        Stub<ICustomerRegistrationInquiryStore>((method, args) => method switch
        {
            nameof(ICustomerRegistrationInquiryStore.GetAsync) => Task.FromResult(record),
            nameof(ICustomerRegistrationInquiryStore.RemoveAsync) => Task.CompletedTask,
            nameof(ICustomerRegistrationInquiryStore.SaveAsync) => Task.CompletedTask,
            _ => throw new InvalidOperationException(method)
        });

    private static ServiceCollection BaseServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication([typeof(StartCustomerRegistrationCommand).Assembly]);
        services.AddSingleton<IDateTimeProvider, FixedClock>();
        services.AddSingleton<IOtpSettings, OtpSettings>();
        services.AddSingleton<ICustomerRegistrationSettings, RegistrationSettings>();
        return services;
    }

    private static Role CustomerRole(DateTime now) => Role.Create("Customer", ApplicationType.Customer, [], now).Value;

    private sealed class BaselineSettings : IRuntimeSettingReader
    {
        public Task<T> GetAsync<T>(string key, T fallback, CancellationToken cancellationToken = default) => Task.FromResult(fallback);

        public Task<IReadOnlyList<RuntimeSettingSnapshot>> DescribeAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<RuntimeSettingSnapshot>>([]);

        public Task InvalidateAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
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
        public OtpOptions Current { get; } = new() { Pepper = "test-only", Length = 6 };
    }

    private sealed class RegistrationSettings : ICustomerRegistrationSettings
    {
        public string EmailDomain => "gpa-customer.com";
        public TimeSpan InquiryTtl => TimeSpan.FromMinutes(30);
        public string AliveDeathStatusValue => CustomerRegistrationOptions.AliveDeathStatus;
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
