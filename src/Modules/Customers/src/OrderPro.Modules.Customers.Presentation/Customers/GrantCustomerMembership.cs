using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerMembership;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class GrantCustomerMembership : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("customer-memberships", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new GrantCustomerMembershipCommand(request.UserId, request.CustomerId),
                cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Access)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }

    internal sealed class Request
    {
        public Guid UserId { get; init; }
        public Guid CustomerId { get; init; }
    }
}
