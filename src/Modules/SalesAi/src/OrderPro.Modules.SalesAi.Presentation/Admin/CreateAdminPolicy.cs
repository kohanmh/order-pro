using System.Text.Json;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Policies.Commands.CreateSalesPolicy;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class CreateAdminPolicy : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("intelligence/admin/sales-ai/policies", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            string json = JsonSerializer.Serialize(new
            {
                code = request.Code,
                priority = request.Priority,
                maxDiscountPercent = request.MaxDiscountPercent,
                maxOffersPerDay = request.MaxOffersPerDay
            });
            Result<Guid> result = await sender.Send(new CreateSalesPolicyCommand(request.Name, json), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Write)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string? Code { get; init; }
        public int Priority { get; init; }
        public decimal MaxDiscountPercent { get; init; }
        public int MaxOffersPerDay { get; init; }
    }
}
