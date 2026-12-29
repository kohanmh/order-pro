using System.Globalization;

namespace OrderPro.Modules.Customers.Infrastructure.Database.Queries;

internal static class CustomerCursorTimestamp
{
    // Send all seven datetime2 digits through the executor without datetime inference.
    // Search statements convert this ISO 8601 parameter back to datetime2(7).
    internal static string? ToParameter(DateTime? timestamp) =>
        timestamp?.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff", CultureInfo.InvariantCulture);
}
