using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerAccess;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class GrantCustomerAccess : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("customer-access-grants", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            IReadOnlyList<GrantCustomerAccessAssignment> assignments = (request.Assignments ?? [])
                .Select(x => new GrantCustomerAccessAssignment(x.CustomerId, x.StoreIds ?? []))
                .ToArray();

            Result result = await sender.Send(
                new GrantCustomerAccessCommand(request.UserId, assignments),
                cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }

    internal sealed class Request
    {
        public Guid UserId { get; init; }
        public IReadOnlyList<Assignment> Assignments { get; init; } = [];
    }

    internal sealed class Assignment
    {
        public Guid CustomerId { get; init; }
        public IReadOnlyList<Guid> StoreIds { get; init; } = [];
    }
}
