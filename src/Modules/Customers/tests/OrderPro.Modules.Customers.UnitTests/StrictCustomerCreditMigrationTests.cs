using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using System.Reflection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.UpdateCustomer;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class StrictCustomerCreditMigrationTests
{
    private static readonly DateTime Now = new(2026, 8, 22, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ConsumeAndReleaseAppendBalancedLedgerRows()
    {
        Customer customer = CustomerFactory.WithUsedCredit(100, 1000, Now);
        Result<CustomerCreditLedger> consumed = customer.ApplyCreditMutation(
            CreditChangeType.Consume, 300, null, Guid.NewGuid(), "order", "consume", Now);
        Result<CustomerCreditLedger> released = customer.ApplyCreditMutation(
            CreditChangeType.Release, 150, null, Guid.NewGuid(), "return", "release", Now);

        Assert.True(consumed.IsSuccess);
        Assert.True(released.IsSuccess);
        Assert.Equal((100m, 400m, 300m), (consumed.Value.BalanceBefore, consumed.Value.BalanceAfter, consumed.Value.Amount));
        Assert.Equal((400m, 250m, 150m), (released.Value.BalanceBefore, released.Value.BalanceAfter, released.Value.Amount));
        Assert.Equal(250, customer.CurrentCredit);
    }

    [Fact]
    public void ConsumeAndReleaseAreIdempotent()
    {
        Customer customer = CustomerFactory.WithUsedCredit(100, 1000, Now);
        var order = Guid.NewGuid();
        Result<CustomerCreditLedger> consumed = customer.ApplyCreditMutation(
            CreditChangeType.Consume, 250, order, null, null, " checkout:42:consume ", Now);

        Assert.True(consumed.IsSuccess);
        Assert.True(consumed.Value.Matches(customer.Id, CreditChangeType.Consume, 250, null, order));
        Assert.Equal("checkout:42:consume", consumed.Value.IdempotencyKey);
    }

    [Fact]
    public void ReusingKeyForDifferentDeltaIsRejected()
    {
        Customer customer = CustomerFactory.WithUsedCredit(100, 1000, Now);
        Result<CustomerCreditLedger> ledger = customer.ApplyCreditMutation(
            CreditChangeType.Consume, 100, null, null, null, "same-key", Now);

        Assert.True(ledger.IsSuccess);
        Assert.False(ledger.Value.Matches(customer.Id, CreditChangeType.Consume, 200, null, null));
        Assert.False(ledger.Value.Matches(customer.Id, CreditChangeType.Release, 100, null, null));
        Assert.Equal(200, customer.CurrentCredit);
    }

    [Fact]
    public void CreditLimitsAndInvalidAmountsRollBack()
    {
        Customer customer = CustomerFactory.WithUsedCredit(100, 1000, Now);
        foreach (decimal invalid in new[] { 0m, -1m })
        {
            Assert.True(customer.ApplyCreditMutation(
                CreditChangeType.Consume, invalid, null, null, null, "bad", Now).IsFailure);
        }

        Assert.True(customer.ApplyCreditMutation(
            CreditChangeType.Consume, 901, null, null, null, "over", Now).IsFailure);
        Assert.True(customer.ApplyCreditMutation(
            CreditChangeType.Release, 101, null, null, null, "release", Now).IsFailure);
        Assert.Equal(100, customer.CurrentCredit);
    }

    [Fact]
    public void LedgerRowsRejectInstanceAndBulkMutation()
    {
        Result<CustomerCreditLedger> ledger = CustomerFactory.WithUsedCredit(0, 100, Now)
            .ApplyCreditMutation(CreditChangeType.Consume, 10, null, null, null, "immutable", Now);
        Assert.True(ledger.IsSuccess);

        IEnumerable<PropertyInfo> businessProperties = typeof(CustomerCreditLedger)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(x => x.Name is nameof(CustomerCreditLedger.Amount)
                or nameof(CustomerCreditLedger.BalanceBefore)
                or nameof(CustomerCreditLedger.BalanceAfter)
                or nameof(CustomerCreditLedger.Description));

        Assert.All(businessProperties, property => Assert.False(property.SetMethod?.IsPublic == true));
    }

    [Fact]
    public void ConcurrentSameKeyConsumesCreditOnce()
    {
        Customer customer = CustomerFactory.WithUsedCredit(0, 1000, Now);
        Result<CustomerCreditLedger> ledger = customer.ApplyCreditMutation(
            CreditChangeType.Consume, 700, null, null, null, "concurrent-order:1:consume", Now);

        Assert.True(ledger.IsSuccess);
        Assert.True(ledger.Value.Matches(customer.Id, CreditChangeType.Consume, 700, null, null));
        Assert.Equal(700, customer.CurrentCredit);
    }

    [Fact]
    public void AdjustmentUpdatesCachedBalanceAndAppendsLedger()
    {
        Customer customer = CustomerFactory.WithUsedCredit(100000, 1000000, Now);
        var actor = Guid.NewGuid();
        Result<CustomerCreditLedger> ledger = customer.ApplyCreditMutation(
            CreditChangeType.Adjust, 250000, null, actor, "reconciliation", null, Now);

        Assert.True(ledger.IsSuccess);
        Assert.Equal((150000m, 100000m, 250000m), (ledger.Value.Amount, ledger.Value.BalanceBefore, ledger.Value.BalanceAfter));
        Assert.Equal(actor, ledger.Value.CreatedByUserId);
        Assert.Equal(250000, customer.CurrentCredit);
    }

    [Fact]
    public void DecreasingUsedCreditIsAudited()
    {
        Customer customer = CustomerFactory.WithUsedCredit(100000, 1000000, Now);
        Result<CustomerCreditLedger> ledger = customer.ApplyCreditMutation(
            CreditChangeType.Adjust, 40000, null, null, "credit reconciliation", null, Now);

        Assert.True(ledger.IsSuccess);
        Assert.Equal(60000, ledger.Value.Amount);
        Assert.Contains("100000.00", ledger.Value.Description, StringComparison.Ordinal);
        Assert.Contains("40000.00", ledger.Value.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void InvalidAdjustmentRollsBackWithoutLedger()
    {
        Customer customer = CustomerFactory.WithUsedCredit(100000, 1000000, Now);
        Assert.True(customer.ApplyCreditMutation(
            CreditChangeType.Adjust, -1, null, null, "invalid", null, Now).IsFailure);
        Assert.True(customer.ApplyCreditMutation(
            CreditChangeType.Adjust, 1000001, null, null, "invalid", null, Now).IsFailure);
        Assert.Equal(100000, customer.CurrentCredit);
    }

    [Fact]
    public void AdjustmentRequiresReasonAndRealChange()
    {
        Customer customer = CustomerFactory.WithUsedCredit(100, 1000, Now);
        Assert.True(customer.ApplyCreditMutation(
            CreditChangeType.Adjust, 200, null, null, "", null, Now).IsFailure);
        Assert.True(customer.ApplyCreditMutation(
            CreditChangeType.Adjust, 100, null, null, "same", null, Now).IsFailure);
    }

    [Fact]
    public void ExistingCustomerCreditCannotBeChangedViaModelSave()
    {
        MethodInfo? setter = typeof(Customer).GetProperty(nameof(Customer.CurrentCredit))!.SetMethod;
        Assert.NotNull(setter);
        Assert.False(setter.IsPublic);
    }

    [Fact]
    public void ModelValidationExplainsInvalidCredit()
    {
        Customer customer = CustomerFactory.Create("Invalid", 100, Now);
        Result<CustomerCreditLedger> error = customer.ApplyCreditMutation(
            CreditChangeType.Consume, 101, null, null, null, null, Now);

        Assert.True(error.IsFailure);
        Assert.Equal(CustomerErrors.InsufficientCredit.Code, error.Error.Code);
        Assert.Equal("اعتبار مشتری کافی نیست.", error.Error.Description);
        Assert.Equal(0, customer.CurrentCredit);
        Assert.Equal(100, customer.CreditLimit);
    }

    [Fact]
    public void CustomerAdminNeverExposesCurrentCreditAsEditable()
    {
        string[] editable = typeof(UpdateCustomerCommand).GetProperties().Select(x => x.Name).ToArray();
        Assert.DoesNotContain(nameof(Customer.CurrentCredit), editable);
        Assert.DoesNotContain(nameof(Customer.CreditLimit), editable);
    }
}
