using FluentValidation;
using FluentValidation.Results;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Application.Validation;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.AdjustCustomerCredit;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;
using OrderPro.Modules.Customers.Application.Customers.Commands.SetCustomerCreditLimit;
using OrderPro.Modules.Customers.Application.Customers.Commands.UpdateCustomer;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateStore;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStoreVendorBranches;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStores;
using OrderPro.Modules.Customers.Application.Stores.Commands.MapStoreVendorBranch;
using OrderPro.Modules.Customers.Application.Stores.Commands.UpdateStore;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class IdempotencyKeyValidationContractTests
{
    private static readonly Guid Id = new("11111111-2222-3333-4444-555555555555");
    private static readonly string[] CustomerPaths = ["Items[0].Id", "Items[0].IdempotencyKey", "Items[0].Name", "Items[0].Code"];
    private static readonly string[] StorePaths = ["Items[0].Id", "Items[0].IdempotencyKey", "Items[0].CustomerId"];
    private static readonly string[] BranchPaths = ["Items[0].IdempotencyKey", "Items[0].StoreId", "Items[0].VendorId", "Items[0].VendorBranchId"];

    private static string?[] Inputs =>
    [
        null, "", " ", "  ", "\t", "\n", "\u2003\u00a0",
        "x", new string('x', IdempotencyKey.MaxLength - 1), new string('x', IdempotencyKey.MaxLength),
        new string('x', IdempotencyKey.MaxLength + 1), new string('x', 5000),
        new string(' ', IdempotencyKey.MaxLength + 1), " " + new string('x', IdempotencyKey.MaxLength) + " ",
        "  Key  ", "a  b", "Case", "case", "سلام ۱۲۳", "é-😀", "129",
        "11111111-2222-3333-4444-555555555555", "user-registered:11111111-2222-3333-4444-555555555555",
        "key:_!/?", string.Concat(Enumerable.Repeat("😀", 80)), string.Concat(Enumerable.Repeat("😀", 81))
    ];

    [Fact]
    public void Shared_rule_preserves_every_original_failure_and_canonical_contract()
    {
        Assert.Equal(160, IdempotencyKey.MaxLength);
        var legacy = new InlineValidator<KeyInput>();
        legacy.RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        var shared = new InlineValidator<KeyInput>();
        shared.RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();

        foreach (string? input in Inputs)
        {
            var model = new KeyInput(input);
            ValidationResult expected = legacy.Validate(model);
            ValidationResult observed = shared.Validate(model);
            AssertFailures(expected.Errors, observed.Errors);
            AssertFailures(observed.Errors, shared.Validate(model).Errors);
            Assert.Equal(input, model.IdempotencyKey);
            bool technical = IdempotencyKey.TryCreate(input, out IdempotencyKey? key);
            if (observed.IsValid)
            {
                Assert.True(technical);
                Assert.Equal(key!.Value, new IdempotencyIdentity("test", "module", input!).Key);
            }
            if (!technical)
            {
                Assert.False(observed.IsValid);
                Assert.ThrowsAny<ArgumentException>(() => new IdempotencyIdentity("test", "module", input!));
            }
        }
        Assert.True(IdempotencyKey.TryCreate(" " + new string('x', 160), out _));
        Assert.False(shared.Validate(new KeyInput(" " + new string('x', 160))).IsValid);
    }

    [Theory]
    [InlineData(CascadeMode.Stop)]
    [InlineData(CascadeMode.Continue)]
    public void Shared_rule_preserves_cascade_display_name_conditions_and_localization(CascadeMode cascade)
    {
        var legacy = new InlineValidator<KeyInput>();
        legacy.RuleFor(x => x.IdempotencyKey).Cascade(cascade).NotEmpty().MaximumLength(160)
            .WithName("Key label").WithSeverity(Severity.Warning).WithState(_ => "state").When(x => x.Required);
        var shared = new InlineValidator<KeyInput>();
        shared.RuleFor(x => x.IdempotencyKey).Cascade(cascade).ValidIdempotencyKey()
            .WithName("Key label").WithSeverity(Severity.Warning).WithState(_ => "state").When(x => x.Required);
        System.Globalization.CultureInfo before = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            foreach (string culture in new[] { "en-US", "fr-FR", "fa-IR" })
            {
                System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo(culture);
                foreach (string? value in Inputs)
                {
                    AssertFailures(legacy.Validate(new KeyInput(value)).Errors, shared.Validate(new KeyInput(value)).Errors);
                    Assert.Empty(shared.Validate(new KeyInput(value, false)).Errors);
                }
            }
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentUICulture = before;
        }
    }

    [Fact]
    public void All_seven_direct_validators_preserve_required_key_contract()
    {
        CheckDirect(new AdjustCustomerCreditCommandValidator(), key => new AdjustCustomerCreditCommand(Id, Id, 0, "fixture", key));
        CheckDirect(new CreateCustomerCommandValidator(), key => new CreateCustomerCommand(Id, "fixture", "fixture", key, "fixture", "fixture"));
        CheckDirect(new SetCustomerCreditLimitCommandValidator(), key => new SetCustomerCreditLimitCommand(Id, 0, "AQIDBAUGBwg=", key));
        CheckDirect(new UpdateCustomerCommandValidator(), key => new UpdateCustomerCommand(Id, "fixture", true, "AQIDBAUGBwg=", key, "fixture", "fixture"));
        CheckDirect(new CreateStoreCommandValidator(), key => new CreateStoreCommand(Id, Id, "fixture", "fixture", key));
        CheckDirect(new UpdateStoreCommandValidator(), key => new UpdateStoreCommand(Id, true, "AQIDBAUGBwg=", key, 0));
        CheckDirect(new MapStoreVendorBranchCommandValidator(), key => new MapStoreVendorBranchCommand(Id, Id, Id, Id, key));
    }

    [Fact]
    public void All_three_import_validators_preserve_order_indexes_and_aggregation()
    {
        CheckImport(new ImportCustomersCommandValidator(),
            keys => new ImportCustomersCommand(keys.Select(key => new ImportCustomerItem(Id, ImportCustomerActions.Upsert, key!, "C", "Customer")).ToArray()));
        CheckImport(new ImportStoresCommandValidator(),
            keys => new ImportStoresCommand(keys.Select(key => new ImportStoreItem(Id, ImportStoreActions.Upsert, key!, Id, "Store", "S")).ToArray()));
        CheckImport(new ImportStoreVendorBranchesCommandValidator(),
            keys => new ImportStoreVendorBranchesCommand(keys.Select(key => new ImportStoreVendorBranchItem(Id, ImportStoreVendorBranchActions.Upsert, key!, Id, Id, Id)).ToArray()));

        var customer = new ImportCustomerItem(Guid.Empty, ImportCustomerActions.Upsert, "", "", "");
        Assert.Equal(CustomerPaths,
            new ImportCustomersCommandValidator().Validate(new ImportCustomersCommand([customer])).Errors.Select(e => e.PropertyName));
        var store = new ImportStoreItem(Guid.Empty, ImportStoreActions.Upsert, "", Guid.Empty, "Store", "S");
        Assert.Equal(StorePaths,
            new ImportStoresCommandValidator().Validate(new ImportStoresCommand([store])).Errors.Select(e => e.PropertyName));
        var branch = new ImportStoreVendorBranchItem(Id, ImportStoreVendorBranchActions.Upsert, "", Guid.Empty, Guid.Empty, Guid.Empty);
        Assert.Equal(BranchPaths,
            new ImportStoreVendorBranchesCommandValidator().Validate(new ImportStoreVendorBranchesCommand([branch])).Errors.Select(e => e.PropertyName));
    }

    [Fact]
    public void Null_collection_behavior_is_unchanged_from_original_import_rule()
    {
        var legacy = new InlineValidator<Batch>();
        legacy.RuleFor(x => x.Items).NotEmpty().Must(items => items.Count <= 5000);
        Exception? expected = Record.Exception(() => legacy.Validate(new Batch(null!)));
        Assert.NotNull(expected);
        Assert.Equal(expected.GetType(), Record.Exception(() => new ImportCustomersCommandValidator().Validate(new ImportCustomersCommand(null!)))?.GetType());
        Assert.Equal(expected.GetType(), Record.Exception(() => new ImportStoresCommandValidator().Validate(new ImportStoresCommand(null!)))?.GetType());
        Assert.Equal(expected.GetType(), Record.Exception(() => new ImportStoreVendorBranchesCommandValidator().Validate(new ImportStoreVendorBranchesCommand(null!)))?.GetType());
    }

    private static void CheckDirect<T>(IValidator<T> validator, Func<string, T> create)
    {
        var legacy = new InlineValidator<KeyInput>();
        legacy.RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        foreach (string? input in Inputs)
        {
            AssertFailures(legacy.Validate(new KeyInput(input)).Errors, validator.Validate(create(input!)).Errors);
        }
    }

    private static void CheckImport<T>(IValidator<T> validator, Func<string?[], T> create)
    {
        var legacy = new InlineValidator<Batch>();
        legacy.RuleFor(x => x.Items).NotEmpty().Must(items => items.Count <= 5000);
        legacy.RuleForEach(x => x.Items).ChildRules(item => item.RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160));

        ValidationFailure emptyExpected = Assert.Single(legacy.Validate(new Batch([])).Errors);
        ValidationFailure emptyObserved = Assert.Single(validator.Validate(create([])).Errors);
        Assert.Equal((emptyExpected.PropertyName, emptyExpected.ErrorCode, emptyExpected.ErrorMessage),
            (emptyObserved.PropertyName, emptyObserved.ErrorCode, emptyObserved.ErrorMessage));
        Assert.Empty(Assert.IsAssignableFrom<System.Collections.IEnumerable>(emptyObserved.AttemptedValue));
        List<string?[]> vectors = [["valid"], ["valid", "other", "third"]];
        foreach (string? input in Inputs)
        {
            vectors.Add([input, "valid", "valid"]);
            vectors.Add(["valid", input, "valid"]);
            vectors.Add(["valid", "valid", input]);
        }
        vectors.Add([null, "valid", new string(' ', 161)]);
        foreach (string?[] keys in vectors)
        {
            AssertFailures(legacy.Validate(new Batch(keys.Select(key => new KeyInput(key)).ToArray())).Errors,
                validator.Validate(create(keys)).Errors);
        }
    }

    private static void AssertFailures(List<ValidationFailure> expected, List<ValidationFailure> observed)
    {
        Assert.Equal(expected.Count, observed.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            ValidationFailure a = expected[i], b = observed[i];
            Assert.Equal((a.PropertyName, a.ErrorCode, a.ErrorMessage, a.AttemptedValue, a.Severity, a.CustomState),
                (b.PropertyName, b.ErrorCode, b.ErrorMessage, b.AttemptedValue, b.Severity, b.CustomState));
            Assert.Equal(a.FormattedMessagePlaceholderValues.OrderBy(x => x.Key), b.FormattedMessagePlaceholderValues.OrderBy(x => x.Key));
        }
    }

    private sealed record KeyInput(string? IdempotencyKey, bool Required = true);
    private sealed record Batch(IReadOnlyList<KeyInput> Items);
}
