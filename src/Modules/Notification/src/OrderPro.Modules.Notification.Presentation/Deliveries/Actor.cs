namespace OrderPro.Modules.Notification.Presentation.Deliveries;

internal static class Actor
{
    public static string? Name(HttpContext httpContext) =>
        httpContext.User.FindFirst("sub")?.Value
        ?? httpContext.User.Identity?.Name;
}
