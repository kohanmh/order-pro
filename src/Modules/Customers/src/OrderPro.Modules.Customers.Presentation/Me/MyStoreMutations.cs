using System.Security.Claims;
using MediatR;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateMyStore;
using OrderPro.Modules.Customers.Application.Stores.Commands.DeactivateMyStore;

namespace OrderPro.Modules.Customers.Presentation.Me;

internal sealed class MyStoreMutations : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        const string path = "me/customers/{customerId:guid}/my-stores";

        app.MapPost(path, async (Guid customerId, Request request, ClaimsPrincipal claims, ISender sender, CancellationToken ct) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId) || VisitorStoreSessionContract.TryRead(claims, out _))
            {
                return Results.Forbid();
            }

            Result<CreateMyStoreResponse> result = await sender.Send(new CreateMyStoreCommand(
                userId,
                customerId,
                request.OperationId,
                request.Name,
                request.PostalCode,
                request.RoleCode,
                request.Phone,
                request.Fax,
                request.VerificationId), ct);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization(Permissions.CustomerProfileRead).HasApiVersion(ApiVersions.V1).WithTags(Tags.Me);

        app.MapPost(path + "/{storeId:guid}/deactivate", async (
            Guid customerId, Guid storeId, ClaimsPrincipal claims, ISender sender, CancellationToken ct) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId) || VisitorStoreSessionContract.TryRead(claims, out _))
            {
                return Results.Forbid();
            }

            Result result = await sender.Send(new DeactivateMyStoreCommand(userId, customerId, storeId), ct);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        }).RequireAuthorization(Permissions.CustomerProfileRead).HasApiVersion(ApiVersions.V1).WithTags(Tags.Me);
    }

    internal sealed record Request(
        Guid OperationId,
        string Name,
        string PostalCode,
        Guid VerificationId,
        string? RoleCode,
        string? Phone,
        string? Fax);
}
