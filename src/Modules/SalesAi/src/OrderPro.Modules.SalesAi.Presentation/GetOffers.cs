using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers;
using MediatR;
using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class GetOffers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("sales-ai/offers", async (
            [AsParameters] Request request,
            ClaimsPrincipal claims,
            ICustomerDirectoryClient customers,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!await customers.CanAccessStoreAsync(request.CustomerId, request.StoreId, cancellationToken))
            {
                return Results.Forbid();
            }

            Result<PaginatedResult<ListedOffer>> result = await sender.Send(
                new ListOffersQuery(
                    request.Page,
                    request.PageSize ?? 10,
                    request.CustomerId,
                    request.StoreId,
                    claims.GetUserId()),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.WriteVisits)
        .Produces<Result<PaginatedResult<ListedOffer>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed class Request
    {
        public int Page { get; init; } = 1;
        public int? PageSize { get; init; } = 10;
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
    }
}
