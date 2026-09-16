using OrderPro.Modules.FieldSales.Domain.SalesLines;

namespace OrderPro.Modules.FieldSales.UnitTests;

public sealed class StrictSalesLineMigrationTests
{
    private readonly Guid _line = Guid.NewGuid();
    private readonly Guid _milk = Guid.NewGuid();
    private readonly Guid _cheese = Guid.NewGuid();
    private readonly Guid _tissue = Guid.NewGuid();

    private IReadOnlySet<Guid> Dairy => new HashSet<Guid> { _milk, _cheese };

    private Guid? Resolved(bool auth = true, bool visitor = true, Guid? line = null, bool active = true) =>
        SalesLineAccessPolicy.ResolveLineId(auth, visitor, line ?? _line, active);

    private IReadOnlySet<Guid>? Allowed(
        IEnumerable<Guid>? line = null,
        IReadOnlySet<Guid>? category = null,
        bool auth = true,
        bool visitor = true,
        bool active = true) =>
        SalesLineAccessPolicy.Resolve(auth, visitor, active, line ?? Dairy, category);

    [Fact]
    public void VisitorLineResolves() => Assert.Equal(_line, Resolved());

    [Fact]
    public void VisitorWithoutLineIsUnrestricted() =>
        Assert.Null(SalesLineAccessPolicy.ResolveLineId(true, true, null, true));

    [Fact]
    public void PlainUserIsUnrestricted() => Assert.Null(Resolved(visitor: false));

    [Fact]
    public void AnonymousUserIsUnrestricted() => Assert.Null(Resolved(auth: false));

    [Fact]
    public void InactiveVisitorIsUnrestricted() => Assert.Null(Resolved(visitor: false));

    [Fact]
    public void InactiveLineLiftsRestriction()
    {
        Assert.Null(Resolved(active: false));
        Assert.Null(Allowed(active: false));
    }

    [Fact]
    public void VisitorSeesOnlyLineProducts() => Assert.Equal(Dairy, Allowed());

    [Fact]
    public void PlainUserSeesEverything() => Assert.Null(Allowed(visitor: false));

    [Fact]
    public void EmptyLineMeansNoRestriction() => Assert.Null(Allowed([]));

    [Fact]
    public void AddingProductWidensCatalogue() => Assert.Equal(3, Allowed([_milk, _cheese, _tissue])!.Count);

    [Fact]
    public void RemovingProductNarrowsCatalogue() => Assert.Equal(new HashSet<Guid> { _milk }, Allowed([_milk]));

    [Fact]
    public void DifferentLinesSeeDifferentProducts()
    {
        IReadOnlySet<Guid>? a = Allowed([_milk, _cheese]);
        IReadOnlySet<Guid>? b = Allowed([_tissue]);
        Assert.DoesNotContain(_tissue, a!);
        Assert.Equal(new HashSet<Guid> { _tissue }, b);
    }

    [Fact]
    public void CatalogueResultHasNoDuplicates()
    {
        P[] products = [new P(_milk), new P(_milk), new P(_cheese)];
        Assert.Equal(2, SalesLineAccessPolicy.Filter(products, x => x.Id, Dairy).Count);
    }

    [Fact]
    public void CategoryGrantNarrowsLine() => Assert.Equal(Dairy, Allowed([_milk, _cheese, _tissue], Dairy));

    [Fact]
    public void LineNarrowsCategoryGrant() =>
        Assert.Equal(Dairy, Allowed(Dairy, new HashSet<Guid> { _milk, _cheese, _tissue }));

    [Fact]
    public void DisjointRestrictionsYieldNothing() =>
        Assert.Empty(Allowed(Dairy, new HashSet<Guid> { _tissue })!);

    [Fact]
    public void OnLineProductMayBeOrdered() => Assert.True(SalesLineAccessPolicy.CanOrder(_milk, Allowed()));

    [Fact]
    public void OffLineProductMayNotBeOrdered() => Assert.False(SalesLineAccessPolicy.CanOrder(_tissue, Allowed()));

    [Fact]
    public void PlainUserMayOrderAnything() =>
        Assert.True(SalesLineAccessPolicy.CanOrder(_tissue, Allowed(visitor: false)));

    [Fact]
    public void UnassignedVisitorMayOrderAnything() => Assert.True(SalesLineAccessPolicy.CanOrder(_tissue, null));

    [Fact]
    public void MissingProductRefusedWhenRestricted() => Assert.False(SalesLineAccessPolicy.CanOrder(null, Allowed()));

    [Fact]
    public void MissingProductAllowedWhenUnrestricted() => Assert.True(SalesLineAccessPolicy.CanOrder(null, null));

    [Fact]
    public void BothRestrictionsMustPass()
    {
        IReadOnlySet<Guid>? allowed = Allowed(Dairy, new HashSet<Guid> { _tissue });
        Assert.False(SalesLineAccessPolicy.CanOrder(_milk, allowed));
        Assert.False(SalesLineAccessPolicy.CanOrder(_tissue, allowed));
    }

    [Fact]
    public void CustomerFacingFilterAppliesLine()
    {
        P[] all = [new P(_milk), new P(_cheese), new P(_tissue)];
        Assert.Equal(2, SalesLineAccessPolicy.Filter(all, x => x.Id, Allowed()).Count);
    }

    [Fact]
    public void QueryRestrictionUsesMembershipJoinShape()
    {
        IReadOnlySet<Guid> membership = SalesLineAccessPolicy.MembershipSet(
            _line,
            Enumerable.Range(0, 3000).Select(_ => Guid.NewGuid()));
        Assert.Equal(3000, membership.Count);
    }

    [Fact]
    public void MembershipSetAvailableWithoutSql() =>
        Assert.Equal(Dairy, SalesLineAccessPolicy.MembershipSet(_line, Dairy));

    [Fact]
    public void MembershipSetEmptyWhenUnrestricted() =>
        Assert.Empty(SalesLineAccessPolicy.MembershipSet(null, Dairy));

    private sealed record P(Guid Id);
}
