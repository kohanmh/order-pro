using System.Globalization;

namespace OrderPro.Modules.Pricing.Infrastructure.Vendors.Configurations;

internal static class VendorSeedData
{
    internal static object[] All { get; } =
    [
        Create(
            id: Guid.Parse("cda1e186-ab1c-9e31-8fe1-67cf3f4c9ef9"),
            name: "گلرنگ پخش",
            code: "1",
            imagePath: "vendors/bed3f33e53c449d791e98e1ecf6dfd05.png",
            createdAtUtc: Utc("2024-03-09T00:00:00")),
        Create(
            id: Guid.Parse("9a68663b-488f-0901-437e-66452e72ca1e"),
            name: "گلپخش اول",
            code: "2",
            imagePath: "vendors/9b9b804d406446719111888e185eae87.png",
            createdAtUtc: Utc("2024-02-05T10:48:47.4022601")),
        Create(
            id: Guid.Parse("f1d860d4-91ff-883c-73e4-45a238ec3836"),
            name: "پخش پدیده پایدار",
            code: "3",
            imagePath: "vendors/4162bf1878cc460c9bcab7de35fbc1af.png",
            createdAtUtc: Utc("2024-03-09T00:00:00")),
        Create(
            id: Guid.Parse("f0751a43-5c6c-5ea9-2cde-5f75f5315ba6"),
            name: "مارینا پخش هستی",
            code: "4",
            imagePath: "vendors/2411a1e109a0409f99e3dba37b9e8f3a.png",
            createdAtUtc: Utc("2024-03-09T00:00:00"))
    ];

    private static DateTime Utc(string value) =>
        DateTime.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

    private static object Create(
        Guid id,
        string name,
        string code,
        string imagePath,
        DateTime createdAtUtc) =>
        new
        {
            Id = id,
            Name = name,
            Code = code,
            Phone = string.Empty,
            Address = string.Empty,
            EconomicCode = string.Empty,
            ImagePath = imagePath,
            IsActive = true,
            CreatedAtUtc = createdAtUtc
        };
}
