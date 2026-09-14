using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Customers.Commands.ReplaceUserAccess;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetUserAccess;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class GetUserAccess : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("user-access/{userId:guid}", async (
            Guid userId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<UserAccessResponse> result =
                await sender.Send(new GetUserAccessQuery(userId), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }
}
