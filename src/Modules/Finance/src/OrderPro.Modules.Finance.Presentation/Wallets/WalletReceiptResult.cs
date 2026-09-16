using Microsoft.AspNetCore.Http;
using OrderPro.Modules.Finance.Application.Wallets;

namespace OrderPro.Modules.Finance.Presentation.Wallets;

internal sealed class WalletReceiptResult(WalletReceiptResponse reference) : IResult
{
    public Task ExecuteAsync(HttpContext httpContext)
    {
        httpContext.Response.StatusCode = StatusCodes.Status200OK;
        httpContext.Response.ContentType = reference.ContentType;
        httpContext.Response.Headers["X-Accel-Redirect"] = reference.InternalRedirect;
        httpContext.Response.Headers.ContentDisposition =
            $"inline; filename*=UTF-8''{Uri.EscapeDataString(reference.FileName)}";
        httpContext.Response.Headers.CacheControl = "private, no-store, max-age=0";
        httpContext.Response.Headers.Pragma = "no-cache";
        httpContext.Response.Headers["X-Content-Type-Options"] = "nosniff";
        httpContext.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        return Task.CompletedTask;
    }
}
