using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class CustomerCreditTests
{
    [Fact]
    public void CreditConsumptionReleaseAndAdjustmentPreserveLedgerBalances()
    {
        DateTime now = DateTime.UtcNow;
        Customer customer = CustomerFactory.Create("Test customer", 1000m, now);

        Result<CustomerCreditLedger> consumed = customer.ApplyCreditMutation(
            CreditChangeType.Consume, 250.125m, Guid.NewGuid(), Guid.NewGuid(), null, "order:1:consume", now);
        Result<CustomerCreditLedger> released = customer.ApplyCreditMutation(
            CreditChangeType.Release, 50.12m, consumed.Value.OrderId, Guid.NewGuid(), null, "order:1:release", now.AddMinutes(1));
        Result<CustomerCreditLedger> adjusted = customer.ApplyCreditMutation(
            CreditChangeType.Adjust, 100m, null, Guid.NewGuid(), "approved correction", "admin:adjust:1", now.AddMinutes(2));

        Assert.True(consumed.IsSuccess);
        Assert.True(released.IsSuccess);
        Assert.True(adjusted.IsSuccess);
        Assert.Equal(250.12m, consumed.Value.BalanceAfter);
        Assert.Equal(200m, released.Value.BalanceAfter);
        Assert.Equal(100m, adjusted.Value.BalanceAfter);
        Assert.Equal(100m, customer.CurrentCredit);
        Assert.Equal(900m, customer.RemainingCredit);
        Assert.Equal(3, CustomerFactory.CreditEventCount(customer));
    }

    [Fact]
    public void CreditCannotExceedLimit()
    {
        Customer customer = CustomerFactory.Create(creditLimit: 100m);

        Result<CustomerCreditLedger> error = customer.ApplyCreditMutation(
            CreditChangeType.Consume, 100.01m, null, null, null, "consume", DateTime.UtcNow);

        Assert.True(error.IsFailure);
        Assert.Equal(CustomerErrors.InsufficientCredit.Code, error.Error.Code);
        Assert.Equal(0m, customer.CurrentCredit);
        Assert.Equal(100m, customer.CreditLimit);
    }

    [Fact]
    public void ReleaseCannotMakeUsedCreditNegative()
    {
        Customer customer = CustomerFactory.Create(creditLimit: 100m);

        Result<CustomerCreditLedger> error = customer.ApplyCreditMutation(
            CreditChangeType.Release, 1m, null, null, null, "release", DateTime.UtcNow);

        Assert.True(error.IsFailure);
    }

    [Fact]
    public void AdjustmentRequiresDescriptionAndDifferentBalance()
    {
        Customer customer = CustomerFactory.Create(creditLimit: 100m);

        Assert.True(customer.ApplyCreditMutation(
            CreditChangeType.Adjust, 50m, null, null, string.Empty, "adjust", DateTime.UtcNow).IsFailure);

        Assert.True(customer.ApplyCreditMutation(
            CreditChangeType.Consume, 50m, null, null, null, "consume", DateTime.UtcNow).IsSuccess);

        Assert.True(customer.ApplyCreditMutation(
            CreditChangeType.Adjust, 50m, null, null, "same", "adjust", DateTime.UtcNow).IsFailure);
    }

    [Fact]
    public void CreditLimitCannotBeNegativeOrBelowUsedBalance()
    {
        Result<Customer> created = Customer.Create(
            "Test", null, "F", "L", "", "", "", "", "", "", -1m,
            "external-customer", "active", null, DateTime.UtcNow);
        Assert.True(created.IsFailure);

        Customer customer = CustomerFactory.Create(creditLimit: 100m);
        Assert.True(customer.ApplyCreditMutation(
            CreditChangeType.Consume, 60m, null, null, null, "consume", DateTime.UtcNow).IsSuccess);
        Assert.True(customer.SetCreditLimit(59m).IsFailure);
    }

    [Fact]
    public void StorePresenceAndLocationValuesAreValidated()
    {
        Result<Store> created = Store.Create(Guid.NewGuid(), "Branch", "B-1", DateTime.UtcNow);
        Assert.True(created.IsSuccess);
        Store store = created.Value;

        Result configured = store.Configure(
            "021", null, "Address", "123", 35.7m, 51.4m, null,
            "legacy", "NFC-1", "QR-1", null, null, 5m, true, DateTime.UtcNow);

        Assert.True(configured.IsSuccess);
        Assert.Equal("NFC-1", store.NfcTagGuid);
        Assert.Equal("QR-1", store.VisitQrCode);
        Assert.True(store.Configure(
            null, null, null, null, 91m, 51m, null, null, null, null, null, null, 0m, true, DateTime.UtcNow).IsFailure);
    }

    [Fact]
    public void VendorBranchMustBelongToSelectedVendor()
    {
        var vendor = Guid.NewGuid();
        Result<StoreVendorBranch> relation = StoreVendorBranch.Create(
            Guid.NewGuid(), vendor, Guid.NewGuid(), vendor);
        Assert.True(relation.IsSuccess);
        Assert.Equal(vendor, relation.Value.VendorId);

        Assert.True(StoreVendorBranch.Create(
            Guid.NewGuid(), vendor, Guid.NewGuid(), Guid.NewGuid()).IsFailure);
    }
}
