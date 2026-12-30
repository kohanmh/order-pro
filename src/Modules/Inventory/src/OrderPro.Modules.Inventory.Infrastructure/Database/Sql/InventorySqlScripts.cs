using System.Reflection;

namespace OrderPro.Modules.Inventory.Infrastructure.Database.Sql;

internal static class InventorySqlScripts
{
    public static string ReserveDistributorOrderStock => Read("usp_ReserveDistributorOrderStock.sql");
    public static string CancelDistributorOrderReservation => Read("usp_CancelDistributorOrderReservation.sql");
    public static string MarkDistributorOrdersReadyToSend => Read("usp_MarkDistributorOrdersReadyToSend.sql");
    public static string ClaimDistributorOrders => Read("usp_ClaimDistributorOrders.sql");
    public static string RecordDistributorDispatchResult => Read("usp_RecordDistributorDispatchResult.sql");
    public static string ApplyDistributorStockSnapshot => Read("usp_ApplyDistributorStockSnapshot.sql");
    public static string SchemaUpgrade => Read("schema-upgrade.sql");

    public static IReadOnlyList<string> AllProcedures =>
    [
        ReserveDistributorOrderStock,
        CancelDistributorOrderReservation,
        MarkDistributorOrdersReadyToSend,
        ClaimDistributorOrders,
        RecordDistributorDispatchResult,
        ApplyDistributorStockSnapshot
    ];

    private static string Read(string fileName)
    {
        Assembly assembly = typeof(InventorySqlScripts).Assembly;
        string resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith(fileName, StringComparison.OrdinalIgnoreCase));
        using Stream stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException(fileName);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
