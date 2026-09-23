using MediatR;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomers;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class SearchCustomers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("customers/search", async (
            string? query,
            int? limit,
            ISender sender,
            CancellationToken cancellationToken) =>
            {
                Result<IReadOnlyList<SearchCustomerResponse>> result =
                    await sender.Send(new SearchCustomersQuery(query ?? string.Empty, limit ?? 20), cancellationToken);

                return result.Match(Results.Ok, ApiResults.Problem);
            })
            .WithName("SearchCustomers")
            .RequireAuthorization()
            .Produces<IReadOnlyList<SearchCustomerResponse>>(StatusCodes.Status200OK)
            .WithTags(Tags.Customers);
    }
}