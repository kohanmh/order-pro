using System.Security.Cryptography;
using OrderPro.Modules.Identity.Application.Abstractions.Security;

namespace OrderPro.Modules.Identity.Presentation.Auth;

internal sealed class TestEncryption : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("auth/secutiry", (
            Request request,
            IEncryptionService encryptionService) =>
        {
            string a = encryptionService.Encrypt(request.Password);
            string b = encryptionService.Decrypt(a);
            string key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            return Results.Ok(new { a, b, key });
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth);
    }

    internal sealed class Request
    {
        public string Password { get; init; } = string.Empty;
    }
}
