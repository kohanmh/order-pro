using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Visits.Commands.CompleteVisit;
using MediatR;
using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;

namespace OrderPro.Modules.SalesAi.Presentation;
internal sealed class CompleteVisit : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("sales-ai/visits/{id:guid}/complete", async (
            Guid id,
            Request request,
            ClaimsPrincipal claims,
            ICustomerDirectoryClient customers,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!await customers.CanAccessStoreAsync(request.CustomerId, request.StoreId, cancellationToken))
            {
                return Results.Forbid();
            }

            Result result = await sender.Send(
                new CompleteVisitCommand(
                    id,
                    claims.GetUserId(),
                    request.CustomerId,
                    request.StoreId),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.WriteVisits)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed class Request
    {
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
    }
}
