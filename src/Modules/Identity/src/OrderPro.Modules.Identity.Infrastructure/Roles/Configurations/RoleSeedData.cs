
using OrderPro.Modules.Identity.Domain.Roles;
namespace OrderPro.Modules.Identity.Infrastructure.Roles.Configurations;

internal static class RoleSeedData
{
    private static readonly DateTime SeededAtUtc = new DateTime(2026, 11, 19, 0, 0, 0, DateTimeKind.Utc);

    internal static object[] All { get; } =
    [
        Create(1, "کاربر ارشد", ApplicationType.All),
        Create(2, "ادمین", ApplicationType.Admin),
        Create(RoleIds.Customer, "مشتری", ApplicationType.Customer),
        Create(4, "فروشنده", ApplicationType.Visitor),
        Create(5, "راننده", ApplicationType.Driver)
    ];

    private static object Create(int id, string name, ApplicationType application) =>
        new
        {
            Id = id,
            Name = name,
            Application = application,
            IsActive = true,
            IsSystemic = true,
            CreatedAtUtc = SeededAtUtc,
            UpdatedAtUtc = SeededAtUtc
        };
}
