namespace OrderPro.Modules.Engagement.UnitTests.CommerceBaseline;

internal static class CommerceBaselineFixtures
{
    public static readonly DateTime ClockUtc = new(2026, 12, 29, 8, 0, 0, DateTimeKind.Utc);
    public static readonly Guid CustomerA = Guid.Parse("20000000-0000-4000-8000-000000000001");
    public static readonly Guid CustomerB = Guid.Parse("20000000-0000-4000-8000-000000000002");
    public static readonly Guid Store1 = Guid.Parse("30000000-0000-4000-8000-000000000001");
    public static readonly Guid BranchA1 = Guid.Parse("50000000-0000-4000-8000-0000000000a1");
    public static readonly Guid BranchB = Guid.Parse("50000000-0000-4000-8000-0000000000b1");
    public static readonly Guid Product1 = Guid.Parse("60000000-0000-4000-8000-000000000001");
    public static readonly Guid Product2 = Guid.Parse("60000000-0000-4000-8000-000000000002");
    public static readonly Guid CustomerGroup = Guid.Parse("71000000-0000-4000-8000-000000000001");
    public static readonly Guid StoreGroup = Guid.Parse("72000000-0000-4000-8000-000000000001");
    public const int Product1Carton = 12;
    public const int Product2Carton = 24;
}
