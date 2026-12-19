namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class DiscountCandidateTargetingParityTests
{
    [Fact]
    public void Unrestricted_discount_survives_when_scope_is_present()
    {
        Assert.True(Matches(restriction: [], scope: [Guid.NewGuid()]));
    }

    [Fact]
    public void Restricted_discount_requires_at_least_one_hit()
    {
        var product = Guid.NewGuid();
        Assert.True(Matches([product], [product, Guid.NewGuid()]));
        Assert.False(Matches([product], [Guid.NewGuid()]));
    }

    [Fact]
    public void Empty_scope_does_not_filter_the_dimension()
    {
        Assert.True(Matches([Guid.NewGuid()], [], scopeEnabled: false));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(99)]
    public void Random_targeting_matches_legacy_exists_rule(int seed)
    {
        for (int i = 0; i < 100; i++)
        {
            int mix = seed * 100 + i;
            Guid[] restriction = [.. Enumerable.Range(0, mix % 6).Select(_ => Guid.NewGuid())];
            Guid[] scope = [.. Enumerable.Range(0, mix % 8).Select(_ => Guid.NewGuid())];
            if (restriction.Length > 0 && mix % 2 == 0)
            {
                scope = [.. scope, restriction[0]];
            }

            bool grouped = Matches(restriction, scope);
            bool legacy = Legacy(restriction, scope);
            Assert.Equal(legacy, grouped);
        }
    }

    private static bool Matches(Guid[] restriction, Guid[] scope, bool scopeEnabled = true)
    {
        if (!scopeEnabled)
        {
            return true;
        }

        if (restriction.Length == 0)
        {
            return true;
        }

        HashSet<Guid> input = [.. scope];
        int hit = restriction.Any(input.Contains) ? 1 : 0;
        return hit != 0;
    }

    private static bool Legacy(Guid[] restriction, Guid[] scope) =>
        restriction.Length == 0 || restriction.Any(scope.Contains);
}
