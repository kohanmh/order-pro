using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Application.Authentication;

namespace OrderPro.BuildingBlocks.Infrastructure.Authentication;

public sealed class VisitorStoreSessionForwardingHandler(IHttpContextAccessor contextAccessor)
    : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        string handle = contextAccessor.HttpContext?.Request
            .Headers[VisitorStoreSessionContract.HeaderName].ToString().Trim() ?? string.Empty;
        if (handle.Length > 0)
        {
            request.Headers.TryAddWithoutValidation(VisitorStoreSessionContract.HeaderName, handle);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
