using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Customers.Commands.DeleteCustomerMembership;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class DeleteCustomerMembership : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("customer-memberships/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new DeleteCustomerMembershipCommand(id), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Access)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }
}
