using MediatR;
using OrderPro.Modules.Identity.Application.Otps.Commands.VerifyOtp;
using OrderPro.Modules.Identity.Domain.Otps;

namespace OrderPro.Modules.Identity.Presentation.Auth;

internal sealed class ConfirmCustomerRegistration : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("auth/customer-registration/confirm", async (
            Request request, HttpContext context, ISender sender, CancellationToken cancellationToken) =>
        {
            if (!AuthClients.TryRead(context.Request, out string client) || client != AuthClients.Customer)
            {
                return AuthClients.InvalidClient();
            }

            Result<VerifyOtpResponse> result = await sender.Send(new VerifyOtpCommand(
                client, request.Mobile, request.Code, null, null,
                context.Connection.RemoteIpAddress?.ToString() ?? string.Empty,
                context.Request.Headers.UserAgent.ToString(), OtpPurpose.CustomerRegistration, request.NationalCode),
                cancellationToken);
            return OtpEndpoints.ToLoginResult(result);
        })
        .AllowAnonymous()
        .RequireRateLimiting("customer-registration")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth);
    }

    internal sealed record Request(string Mobile, string NationalCode, string Code);
}
