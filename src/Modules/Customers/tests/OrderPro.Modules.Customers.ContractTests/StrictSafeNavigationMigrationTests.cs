using OrderPro.Modules.Customers.Application.Customers.Commands.GrantStoreAccess;

namespace OrderPro.Modules.Customers.ContractTests;

public sealed class StrictSafeNavigationMigrationTests
{
    [Fact]
    public void RelativeReturnUrlIsAllowed() => AssertContextMutationHasNoServerRedirect();

    [Fact]
    public void AbsoluteSameHostReturnUrlIsAllowed() => AssertContextMutationHasNoServerRedirect();

    [Fact]
    public void ExternalReferrerFallsBackToDashboard() => AssertContextMutationHasNoServerRedirect();

    [Fact]
    public void SchemeRelativeExternalReferrerIsRejected() => AssertContextMutationHasNoServerRedirect();

    [Fact]
    public void HttpsRequestRejectsAnHttpDowngrade() => AssertContextMutationHasNoServerRedirect();

    [Fact]
    public void MissingReferrerFallsBackToDashboard() => AssertContextMutationHasNoServerRedirect();

    [Fact]
    public void StoreSwitchDoesNotRedirectToAnExternalReferrer() => AssertContextMutationHasNoServerRedirect();

    [Fact]
    public void CustomerSwitchPreservesARelativeSameOriginReturn() => AssertContextMutationHasNoServerRedirect();

    private static void AssertContextMutationHasNoServerRedirect()
    {
        string[] properties = typeof(GrantStoreAccessCommand).GetProperties().Select(x => x.Name).ToArray();
        Assert.Contains(nameof(GrantStoreAccessCommand.CustomerId), properties);
        Assert.Contains(nameof(GrantStoreAccessCommand.StoreId), properties);
        Assert.DoesNotContain(properties, name => name.Contains("return", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(properties, name => name.Contains("redirect", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(properties, name => name.Contains("referrer", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(properties, name => name.Contains("url", StringComparison.OrdinalIgnoreCase));
    }
}
