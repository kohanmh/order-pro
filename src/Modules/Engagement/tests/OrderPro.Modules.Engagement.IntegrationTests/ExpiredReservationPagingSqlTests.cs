using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.IntegrationTests;

public sealed class ExpiredReservationPagingSqlTests
{
    [Fact]
    public void Sql_server_translates_the_expiry_and_id_cursor_without_a_database_connection()
    {
        DbContextOptions<EngagementDbContext> options = new DbContextOptionsBuilder<EngagementDbContext>()
            .UseSqlServer("Server=(local);Database=Unused;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        using var context = new EngagementDbContext(options);
        DateTime expiresAt = new(2026, 11, 28, 0, 0, 0, DateTimeKind.Utc);
        var cursorId = Guid.NewGuid();

        string sql = context.Set<DiscountReservation>().AsNoTracking()
            .Where(item => item.State == DiscountReservationState.Reserved
                && item.ExpiresAtUtc < expiresAt.AddDays(1)
                && (item.ExpiresAtUtc > expiresAt
                    || item.ExpiresAtUtc == expiresAt && item.Id.CompareTo(cursorId) > 0))
            .OrderBy(item => item.ExpiresAtUtc)
            .ThenBy(item => item.Id)
            .Take(100)
            .ToQueryString();

        Assert.Contains("ExpiresAtUtc", sql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY", sql, StringComparison.Ordinal);
    }
}
