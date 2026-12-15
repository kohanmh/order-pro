using System.Security.Claims;
using MediatR;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.Stores.Commands.InquireMyStorePostalCode;

namespace OrderPro.Modules.Customers.Presentation.Me;

internal sealed class InquireMyStorePostalCode : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("me/customers/{customerId:guid}/my-stores/postal-inquiry", async (
            Guid customerId,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId) || VisitorStoreSessionContract.TryRead(claims, out _))
            {
                return Results.Forbid();
            }

            Result<InquireMyStorePostalCodeResponse> result = await sender.Send(
                new InquireMyStorePostalCodeCommand(userId, customerId, request.PostalCode),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerProfileRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Me);
    }

    internal sealed record Request(string PostalCode);
}