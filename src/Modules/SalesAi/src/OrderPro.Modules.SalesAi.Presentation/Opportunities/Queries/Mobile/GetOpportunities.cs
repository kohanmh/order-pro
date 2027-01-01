using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Opportunities.Queries.ListOpportunities;
using MediatR;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class GetOpportunities : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("sales-ai/opportunities", async (
            Guid customerId,
            Guid storeId,
            ICustomerDirectoryClient customers,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!await customers.CanAccessStoreAsync(customerId, storeId, cancellationToken))
            {
                return Results.Forbid();
            }

            Result<IReadOnlyList<ListedOpportunity>> result = await sender.Send(
                new ListOpportunitiesQuery(customerId, storeId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.WriteVisits)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }
}
