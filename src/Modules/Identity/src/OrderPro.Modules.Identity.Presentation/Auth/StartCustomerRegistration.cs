using MediatR;
using OrderPro.Modules.Identity.Application.Otps.Commands.StartCustomerRegistration;

namespace OrderPro.Modules.Identity.Presentation.Auth;

internal sealed class StartCustomerRegistration : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("auth/customer-registration/start", async (
            Request request, HttpContext context, ISender sender, CancellationToken cancellationToken) =>
        {
            if (!AuthClients.TryRead(context.Request, out string client) || client != AuthClients.Customer)
            {
                return AuthClients.InvalidClient();
            }

            var command = new StartCustomerRegistrationCommand(
                request.Mobile, request.NationalCode, request.FirstName, request.LastName,
                request.Email, context.Connection.RemoteIpAddress?.ToString() ?? string.Empty);
            return OtpEndpoints.ToResult(await sender.Send(command, cancellationToken));
        })
        .AllowAnonymous()
        .RequireRateLimiting("customer-registration")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth);
    }

    internal sealed record Request(string Mobile, string NationalCode, string FirstName, string LastName, string Email);
}
