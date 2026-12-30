using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.AdjustCustomerCredit;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class IdempotencyKeyTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("  ")]
    [InlineData("\t")]
    [InlineData("\n")]
    [InlineData("\u2003\u00a0")]
    public void Missing_keys_cannot_construct_identity(string? input)
    {
        Assert.False(IdempotencyKey.TryCreate(input, out IdempotencyKey? key));
        Assert.Null(key);
        Assert.ThrowsAny<ArgumentException>(() => new IdempotencyIdentity("test", "module", input!));
    }

    [Theory]
    [InlineData("a", "a")]
    [InlineData("  AbC  ", "AbC")]
    [InlineData(" a \t b ", "a \t b")]
    [InlineData("\u2003سلام ۱۲۳\u00a0", "سلام ۱۲۳")]
    [InlineData("  A-é-😀_:!\t", "A-é-😀_:!")]
    [InlineData("123", "123")]
    [InlineData("user-registered:40000000-0000-0000-0000-000000000004", "user-registered:40000000-0000-0000-0000-000000000004")]
    [InlineData("40000000-0000-0000-0000-000000000004", "40000000-0000-0000-0000-000000000004")]
    public void Canonical_key_preserves_characters_and_is_idempotent(string input, string expected)
    {
        Assert.True(IdempotencyKey.TryCreate(input, out IdempotencyKey? key));
        Assert.Equal(expected, key.Value);
        Assert.Equal(key, IdempotencyKey.Create(key.Value));
        Assert.Equal(new IdempotencyIdentity("test", "module", expected), new IdempotencyIdentity("test", "module", input));
    }

    [Fact]
    public void Storage_units_and_public_raw_limit_are_distinct()
    {
        string max = new('x', 160);
        Assert.Equal(159, IdempotencyKey.Create(new string('x', 159)).Value.Length);
        Assert.Equal(160, IdempotencyKey.Create(max).Value.Length);
        Assert.Equal(max, IdempotencyKey.Create(" " + max + " ").Value);
        Assert.False(IdempotencyKey.TryCreate(max + "x", out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => new IdempotencyIdentity("test", "module", max + "x"));
        string supplementary = string.Concat(Enumerable.Repeat("😀", 80));
        Assert.Equal(160, IdempotencyKey.Create(supplementary).Value.Length);
        Assert.False(IdempotencyKey.TryCreate(supplementary + "x", out _));
        Assert.NotEqual(IdempotencyKey.Create("AbC"), IdempotencyKey.Create("abc"));
        Assert.NotEqual(IdempotencyKey.Create("é"), IdempotencyKey.Create("e\u0301"));

        var validator = new AdjustCustomerCreditCommandValidator();
        var command = new AdjustCustomerCreditCommand(Guid.NewGuid(), Guid.NewGuid(), 25, "note", max);
        Assert.True(validator.Validate(command).IsValid);
        FluentValidation.Results.ValidationResult rejected = validator.Validate(command with { IdempotencyKey = " " + max + " " });
        Assert.Equal("IdempotencyKey", Assert.Single(rejected.Errors).PropertyName);
        Assert.Equal("MaximumLengthValidator", rejected.Errors[0].ErrorCode);
    }

    [Fact]
    public void Credit_domain_preserves_legacy_optional_key_and_shared_limit()
    {
        Customer customer = CustomerFactory.Create(creditLimit: 100m);
        Result<CustomerCreditLedger> result = customer.ApplyCreditMutation(CreditChangeType.Consume, 1, null, null, null, "  Ab C  ", DateTime.UtcNow);
        Assert.Equal("Ab C", result.Value.IdempotencyKey);
        Assert.Equal(string.Empty, customer.ApplyCreditMutation(CreditChangeType.Consume, 1, null, null, null, null, DateTime.UtcNow).Value.IdempotencyKey);
        Assert.Equal(CustomerErrors.IdempotencyKeyRequired, customer.ApplyCreditMutation(CreditChangeType.Consume, 1, null, null, null, new string('x', 161), DateTime.UtcNow).Error);
        Assert.Equal(2m, customer.CurrentCredit);
    }
}
