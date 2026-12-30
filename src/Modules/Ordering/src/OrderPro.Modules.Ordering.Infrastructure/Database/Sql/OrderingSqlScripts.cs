using System.Reflection;

namespace OrderPro.Modules.Ordering.Infrastructure.Database.Sql;

internal static class OrderingSqlScripts
{
    public static string DistributorOrderingUpgrade => Read("distributor-ordering-upgrade.sql");

    private static string Read(string fileName)
    {
        Assembly assembly = typeof(OrderingSqlScripts).Assembly;
        string resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith(fileName, StringComparison.OrdinalIgnoreCase));
        using Stream stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException(fileName);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
