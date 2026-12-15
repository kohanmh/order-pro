using System.Reflection;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Otps.Commands.InquireCustomerRegistration;

namespace OrderPro.Modules.Identity.IntegrationTests;

public sealed class CustomerRegistrationInquireTests
{
    [Fact]
    public async Task Successful_inquiry_stores_verification_and_returns_identity_fields()
    {
        CustomerRegistrationInquiryRecord? saved = null;
        List<string> steps = [];
        ServiceCollection services = BaseServices();
        services.AddSingleton(Stub<IShahkarVerifier>((method, _) =>
        {
            Assert.Equal(nameof(IShahkarVerifier.VerifyAsync), method);
            steps.Add("shahkar");
            return Task.FromResult(Result.Success(true));
        }));
        services.AddSingleton(Stub<IIdentityInquiry>((method, args) =>
        {
            Assert.Equal(nameof(IIdentityInquiry.InquireAsync), method);
            Assert.Equal("1819640272", args[0]);
            Assert.Equal("1354/06/21", args[1]);
            steps.Add("identity");
            return Task.FromResult(Result.Success(new IdentityInquiryResult(
                "Ali", "Rezaei", "Hassan", "1354/06/21", "1819640272", "مرد", "زنده", "12", null, null, null, "track")));
        }));
        services.AddSingleton(Stub<ICustomerRegistrationInquiryStore>((method, args) =>
        {
            Assert.Equal(nameof(ICustomerRegistrationInquiryStore.SaveAsync), method);
            saved = Assert.IsType<CustomerRegistrationInquiryRecord>(args[0]);
            steps.Add("save");
            return Task.CompletedTask;
        }));

        await using ServiceProvider provider = services.BuildServiceProvider();
        Result<InquireCustomerRegistrationResponse> result = await provider.GetRequiredService<ISender>().Send(
            new InquireCustomerRegistrationCommand("09120000000", "1819640272", "1354/06/21"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(["shahkar", "identity", "save"], steps);
        Assert.Equal("Ali", result.Value.FirstName);
        Assert.Equal("Rezaei", result.Value.LastName);
        Assert.Equal("مرد", result.Value.Gender);
        Assert.Equal("Hassan", result.Value.FatherName);
        Assert.Equal("12", result.Value.IdentityNo);
        Assert.NotEqual(Guid.Empty, result.Value.VerificationId);
        Assert.NotNull(saved);
        Assert.Equal("09120000000", saved!.Mobile);
        Assert.Equal("1354/06/21", saved.BirthDate);
    }

    [Fact]
    public async Task Null_identityNo_falls_back_to_national_code()
    {
        CustomerRegistrationInquiryRecord? saved = null;
        ServiceCollection services = BaseServices();
        services.AddSingleton(Stub<IShahkarVerifier>((_, _) => Task.FromResult(Result.Success(true))));
        services.AddSingleton(Stub<IIdentityInquiry>((_, _) => Task.FromResult(Result.Success(new IdentityInquiryResult(
            "Ali", "Rezaei", "Hassan", "1354/06/21", "1819640272", "مرد", "زنده", null, null, null, null, "track")))));
        services.AddSingleton(Stub<ICustomerRegistrationInquiryStore>((method, args) =>
        {
            Assert.Equal(nameof(ICustomerRegistrationInquiryStore.SaveAsync), method);
            saved = Assert.IsType<CustomerRegistrationInquiryRecord>(args[0]);
            return Task.CompletedTask;
        }));

        await using ServiceProvider provider = services.BuildServiceProvider();
        Result<InquireCustomerRegistrationResponse> result = await provider.GetRequiredService<ISender>().Send(
            new InquireCustomerRegistrationCommand("09120000000", "1819640272", "1354/06/21"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("1819640272", result.Value.IdentityNo);
        Assert.Equal("1819640272", saved!.IdentityNo);
    }

    [Fact]
    public async Task Shahkar_mismatch_stops_before_identity_inquiry()
    {
        List<string> steps = [];
        ServiceCollection services = BaseServices();
        services.AddSingleton(Stub<IShahkarVerifier>((_, _) =>
        {
            steps.Add("shahkar");
            return Task.FromResult(Result.Success(false));
        }));
        services.AddSingleton(Stub<IIdentityInquiry>((_, _) => throw new InvalidOperationException()));
        services.AddSingleton(Stub<ICustomerRegistrationInquiryStore>((_, _) => throw new InvalidOperationException()));

        await using ServiceProvider provider = services.BuildServiceProvider();
        Result<InquireCustomerRegistrationResponse> result = await provider.GetRequiredService<ISender>().Send(
            new InquireCustomerRegistrationCommand("09120000000", "1819640272", "1354/06/21"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("Registration.ShahkarMismatch", result.Error.Code);
        Assert.Equal(["shahkar"], steps);
    }

    [Theory]
    [InlineData(null, "Registration.IdentityUnavailable")]
    [InlineData("", "Registration.IdentityUnavailable")]
    [InlineData("نامشخص", "Registration.IdentityUnavailable")]
    [InlineData("فوت شده", "Registration.PersonDeceased")]
    [InlineData("زنده", null)]
    public void Death_status_rules_match_product_contract(string? deathStatus, string? expectedCode)
    {
        Result result = InquireCustomerRegistrationCommandHandler.EvaluateDeathStatus(
            deathStatus, CustomerRegistrationOptions.AliveDeathStatus);
        if (expectedCode is null)
        {
            Assert.True(result.IsSuccess);
        }
        else
        {
            Assert.True(result.IsFailure);
            Assert.Equal(expectedCode, result.Error.Code);
        }
    }

    [Fact]
    public async Task Deceased_person_does_not_store_verification()
    {
        List<string> steps = [];
        ServiceCollection services = BaseServices();
        services.AddSingleton(Stub<IShahkarVerifier>((_, _) =>
        {
            steps.Add("shahkar");
            return Task.FromResult(Result.Success(true));
        }));
        services.AddSingleton(Stub<IIdentityInquiry>((_, _) =>
        {
            steps.Add("identity");
            return Task.FromResult(Result.Success(new IdentityInquiryResult(
                "Ali", "Rezaei", null, null, null, null, "فوت شده", null, null, null, null, null)));
        }));
        services.AddSingleton(Stub<ICustomerRegistrationInquiryStore>((_, _) => throw new InvalidOperationException()));

        await using ServiceProvider provider = services.BuildServiceProvider();
        Result<InquireCustomerRegistrationResponse> result = await provider.GetRequiredService<ISender>().Send(
            new InquireCustomerRegistrationCommand("09120000000", "1819640272", "1354/06/21"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("Registration.PersonDeceased", result.Error.Code);
        Assert.Equal(["shahkar", "identity"], steps);
    }

    private static ServiceCollection BaseServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication([typeof(InquireCustomerRegistrationCommand).Assembly]);
        services.AddSingleton<IDateTimeProvider, FixedClock>();
        services.AddSingleton<ICustomerRegistrationSettings, RegistrationSettings>();
        return services;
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

    private sealed class RegistrationSettings : ICustomerRegistrationSettings
    {
        public string EmailDomain => "gpa-customer.com";
        public TimeSpan InquiryTtl => TimeSpan.FromMinutes(30);
        public string AliveDeathStatusValue => CustomerRegistrationOptions.AliveDeathStatus;
    }
}
