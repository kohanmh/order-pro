namespace OrderPro.Modules.Catalog.UnitTests.CommerceBaseline;

internal static class CommerceBaselineFixtures
{
    public static readonly DateTime ClockUtc = new(2026, 12, 29, 8, 0, 0, DateTimeKind.Utc);
    public static readonly Guid CustomerA = Guid.Parse("20000000-0000-4000-8000-000000000001");
    public static readonly Guid Store1 = Guid.Parse("30000000-0000-4000-8000-000000000001");
    public static readonly Guid Store2 = Guid.Parse("30000000-0000-4000-8000-000000000002");
    public static readonly Guid CompanyA = Guid.Parse("40000000-0000-4000-8000-00000000000a");
    public static readonly Guid BranchA1 = Guid.Parse("50000000-0000-4000-8000-0000000000a1");
    public static readonly Guid BranchA2Unauthorized = Guid.Parse("50000000-0000-4000-8000-0000000000a2");
    public static readonly Guid Product1 = Guid.Parse("60000000-0000-4000-8000-000000000001");
    public static readonly Guid Product2 = Guid.Parse("60000000-0000-4000-8000-000000000002");
    public static readonly Guid Product4NoOffer = Guid.Parse("60000000-0000-4000-8000-000000000004");
    public static readonly Guid Product5ForbiddenCategory = Guid.Parse("60000000-0000-4000-8000-000000000005");
    public static readonly Guid BranchB = Guid.Parse("50000000-0000-4000-8000-0000000000b1");
    public static readonly Guid AllowedCategory = Guid.Parse("70000000-0000-4000-8000-000000000001");
    public static readonly Guid ForbiddenCategory = Guid.Parse("70000000-0000-4000-8000-000000000002");
    public const int Product1MinOrder = 12;
    public const int Product1OfferMin = 6;
    public const int Product1Pack = 6;
    public const int Product1Carton = 12;
    public const int Product2Pack = 1;
    public const int Product2Carton = 24;
}
