using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomer;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Caching;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class GetCustomer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("customers/{id:guid}", async (Guid id, ISender sender, ICacheService cacheService, CancellationToken cancellationToken) =>
        {
            string cacheKey = $"customer:{id}";
            CustomerResponse? customerResponse = await cacheService.GetAsync<CustomerResponse>(cacheKey, cancellationToken);
            if (customerResponse is not null)
            {
                return Results.Ok(customerResponse);
            }
            Result<CustomerResponse> result = await sender.Send(new GetCustomerQuery(id), cancellationToken);

            if (result.IsSuccess)
            {
                await cacheService.SetAsync(cacheKey, result.Value, null, cancellationToken);
            }

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }
}
