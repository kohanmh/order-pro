using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUser;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class GetUserProfile : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("users/profile", async (ClaimsPrincipal claims, ISender sender) =>
        {
            Result<UserResponse> result = await sender.Send(new GetUserQuery(claims.GetUserId()));
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetUser)
        .HasApiVersion(ApiVersions.V1)
        .Produces<Result<UserResponse>>(StatusCodes.Status200OK, "application/json")
        .WithTags(Tags.Identity);
    }
}
