namespace OrderPro.Modules.FieldSales.Presentation;

internal static class Permissions
{
    internal const string GetSalesRoutes = "sales-routes:read";
    internal const string ReadFieldSales = "fieldsales:read";
    internal const string ManageFieldSales = "fieldsales:write";

    /// <summary>Visitor / seller mobile app gate.</summary>
    internal const string VisitorAppAccess = "visitor-app:access";
}
