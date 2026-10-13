using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Finance.Application.Abstractions.Wallets;
using OrderPro.Modules.Finance.Application.Wallets;

namespace OrderPro.Modules.Finance.Presentation.Wallets;

internal static class WalletReceiptHttp
{
    public static async Task<IResult> RespondAsync(
        Result<WalletReceiptResponse> result,
        IWalletReceiptStore? store,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (result.IsFailure)
        {
            return ApiResults.Problem(result);
        }

        WalletReceiptResponse receipt = result.Value;
        if (store is not null)
        {
            Result<Stream> opened = await store.OpenReadAsync(receipt.ObjectKey, cancellationToken);
            if (opened.IsSuccess)
            {
                httpContext.Response.Headers.CacheControl = "private, no-store, max-age=0";
                httpContext.Response.Headers.Pragma = "no-cache";
                httpContext.Response.Headers["X-Content-Type-Options"] = "nosniff";
                httpContext.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
                return Results.Stream(
                    opened.Value,
                    receipt.ContentType,
                    receipt.FileName,
                    enableRangeProcessing: false);
            }
        }

        return new WalletReceiptResult(receipt);
    }
}
