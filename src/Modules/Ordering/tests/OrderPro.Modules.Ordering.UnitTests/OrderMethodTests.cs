using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Domain.Methods;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class OrderMethodTests
{
    [Fact]
    public void DefaultMethodMustStayActive()
    {
        Result<PaymentMethod> result = PaymentMethod.Create(
            "wallet",
            "Wallet",
            "",
            0,
            isDefault: true,
            isActive: false,
            usesCustomerCredit: false,
            usesWallet: true,
            DateTime.UtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal(MethodErrors.DefaultMustBeActive.Code, result.Error.Code);
    }

    [Fact]
    public void Create_treats_null_description_as_empty()
    {
        Result<PaymentMethod> result = PaymentMethod.Create(
            "cash",
            "Cash",
            null,
            0,
            isDefault: false,
            isActive: true,
            usesCustomerCredit: false,
            usesWallet: false,
            DateTime.UtcNow);

        Assert.True(result.IsSuccess);
        Assert.Equal(string.Empty, result.Value.Description);
    }

    [Fact]
    public void PaymentCannotUseCreditAndWalletTogether()
    {
        Result<PaymentMethod> result = PaymentMethod.Create(
            "mixed",
            "Mixed",
            "",
            0,
            isDefault: false,
            isActive: true,
            usesCustomerCredit: true,
            usesWallet: true,
            DateTime.UtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal(MethodErrors.FundingConflict.Code, result.Error.Code);
    }

    [Fact]
    public void MethodCodeIsCanonicalAndArchivePreservesRow()
    {
        DateTime now = DateTime.UtcNow;
        DeliveryMethod method = OrderingFactory.Value(DeliveryMethod.Create(
            " Courier ",
            "Courier",
            "",
            1,
            isDefault: false,
            isActive: true,
            now));

        Result archived = method.Archive(now);

        Assert.Equal("courier", method.Code);
        Assert.True(archived.IsSuccess);
        Assert.False(method.IsActive);
    }
}
