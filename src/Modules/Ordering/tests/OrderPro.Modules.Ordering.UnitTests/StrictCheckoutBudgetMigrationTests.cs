using OrderPro.Modules.Ordering.Domain.Checkout;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class StrictCheckoutBudgetMigrationTests
{
    private static readonly DateTime Now = new(2026, 8, 23, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void LegacyCheckoutCapturesAnEmptyOptionalAddressWithoutInventingOne(string? value) =>
        Assert.Equal(string.Empty, CheckoutDeliverySnapshotPolicy.Capture(value));

    [Fact]
    public void CheckoutTrimsTheAddressSnapshotWhenOneExists() =>
        Assert.Equal("نشانی تحویل", CheckoutDeliverySnapshotPolicy.Capture("  نشانی تحویل  "));

    [Fact]
    public void MultiLineOrderTotalsAreUnchanged()
    {
        Order order = OrderingFactory.Value(Order.Create(Guid.NewGuid(), Guid.NewGuid(), Now, Guid.NewGuid()));
        for (int i = 0; i < 6; i++)
        {
            Assert.True(order.AddLine(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                2,
                1_000,
                "IRR",
                Now,
                Now.AddMinutes(-1),
                Now.AddHours(1)).IsSuccess);
        }

        Assert.Equal(6, order.Lines.Count);
        Assert.Equal(12_000, order.TotalMinorUnits);
    }

    [Fact]
    public void OneUnavailableLineStillBlocksTheWholeOrder()
    {
        Guid[] expected = Enumerable.Range(1, 6).Select(_ => Guid.NewGuid()).ToArray();
        IEnumerable<(Guid Id, string Value)> resolved = expected.Take(5).Select(x => (Id: x, Value: "ok"));
        Result<IReadOnlyDictionary<Guid, (Guid Id, string Value)>> preflight =
            CheckoutPreflightPolicy.IndexComplete(expected, resolved, x => x.Id);

        Assert.True(preflight.IsFailure);
        Assert.Equal(CheckoutErrors.PreflightIncomplete.Code, preflight.Error.Code);
        Assert.Equal(CheckoutErrors.PreflightIncomplete.Description, preflight.Error.Description);

        Order order = OrderingFactory.Value(Order.Create(Guid.NewGuid(), Guid.NewGuid(), Now));
        for (int i = 0; i < expected.Length; i++)
        {
            Result added = i < 5
                ? order.AddLine(
                    expected[i],
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    1,
                    1_000,
                    "IRR",
                    Now,
                    Now.AddMinutes(-1),
                    Now.AddHours(1))
                : order.AddLine(
                    Guid.Empty,
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    1,
                    1_000,
                    "IRR",
                    Now,
                    Now.AddMinutes(-1),
                    Now.AddHours(1));

            if (i == 5)
            {
                Assert.True(added.IsFailure);
                break;
            }

            Assert.True(added.IsSuccess);
        }

        Assert.Equal(5, order.Lines.Count);
    }

    [Fact]
    public void CartLinesAreNotAQueryMultiplier()
    {
        int expectedEnumerations = 0;
        int resolvedEnumerations = 0;
        Guid[] ids = Enumerable.Range(1, 100).Select(_ => Guid.NewGuid()).ToArray();

        IEnumerable<Guid> Expected()
        {
            expectedEnumerations++;
            foreach (Guid id in ids)
            {
                yield return id;
            }
        }

        IEnumerable<(Guid Id, int Value)> Resolved()
        {
            resolvedEnumerations++;
            foreach (Guid id in ids)
            {
                yield return (id, 1);
            }
        }

        Result<IReadOnlyDictionary<Guid, (Guid Id, int Value)>> map =
            CheckoutPreflightPolicy.IndexComplete(Expected(), Resolved(), x => x.Id);

        Assert.True(map.IsSuccess);
        Assert.Equal(100, map.Value.Count);
        Assert.Equal(1, expectedEnumerations);
        Assert.Equal(1, resolvedEnumerations);

        Result<IReadOnlyDictionary<Guid, (Guid Id, int Value)>> incomplete =
            CheckoutPreflightPolicy.IndexComplete(ids, ids.Take(99).Select(id => (Id: id, Value: 1)), x => x.Id);
        Assert.True(incomplete.IsFailure);
        Assert.Equal(CheckoutErrors.PreflightIncomplete.Code, incomplete.Error.Code);
    }
}
