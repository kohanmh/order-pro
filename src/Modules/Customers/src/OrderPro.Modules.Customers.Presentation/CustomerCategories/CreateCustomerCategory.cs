using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Create;

namespace OrderPro.Modules.Customers.Presentation.CustomerCategories;

internal sealed class CreateCustomerCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("customer-categories", async (Request request, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = new CreateCustomerCategoryCommand(
                request.Name,
                request.Slug,
                request.Description,
                request.Color,
                request.SortOrder);

            Result<Guid> result = await sender.Send(command, cancellationToken);

            return result.Match(
                id => Results.Created($"/customer-categories/{id}", new { id }),
                ApiResults.Problem
            );
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.CustomerCategories);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string Slug { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public string Color { get; init; } = string.Empty;
        public int SortOrder { get; init; }
    }
}