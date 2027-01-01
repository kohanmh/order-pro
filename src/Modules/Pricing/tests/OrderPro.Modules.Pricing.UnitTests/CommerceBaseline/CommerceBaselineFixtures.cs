namespace OrderPro.Modules.Pricing.UnitTests.CommerceBaseline;

internal static class CommerceBaselineFixtures
{
    public static readonly DateTime ClockUtc = new(2026, 12, 29, 8, 0, 0, DateTimeKind.Utc);
    public static readonly Guid CustomerA = Guid.Parse("20000000-0000-4000-8000-000000000001");
    public static readonly Guid Store1 = Guid.Parse("30000000-0000-4000-8000-000000000001");
    public static readonly Guid Product1 = Guid.Parse("60000000-0000-4000-8000-000000000001");
    public static readonly Guid Product3NoPrice = Guid.Parse("60000000-0000-4000-8000-000000000003");
    public const decimal ListedGross1000 = 1000m;
    public const decimal Tax10 = 10m;
}
