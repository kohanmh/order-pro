using System.Security.Claims;
using MediatR;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Commands.Create;

namespace OrderPro.Modules.Customers.Presentation.VendorBranchAccessRequests;

internal sealed class CreateVendorBranchAccessRequest : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("customers/{customerId:guid}/stores/{storeId:guid}/vendor-branch-access-requests", async (
            Guid customerId,
            Guid storeId,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            if (VisitorStoreSessionContract.TryRead(claims, out _))
            {
                return Results.Forbid();
            }

            var command = new CreateVendorBranchAccessRequestCommand(
                userId,
                customerId,
                storeId,
                request.VendorId);

            Result <Guid> result = await sender.Send(command, cancellationToken);

            return result.Match(
                id => Results.Json(new { id }, statusCode: StatusCodes.Status201Created),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerProfileRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }

    internal sealed record Request(
        Guid VendorId);
}
