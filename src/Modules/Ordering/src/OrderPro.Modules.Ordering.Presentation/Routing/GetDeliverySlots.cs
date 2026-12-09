using OrderPro.BuildingBlocks.Domain.ValueObjects;
using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliverySlots;

namespace OrderPro.Modules.Ordering.Presentation.Routing;

internal sealed class GetDeliverySlots : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/routing/slots", async (
            string? period,
            PersianDate? from,
            PersianDate? to,
            string? searchTerm,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<DeliverySlotResponse>> result = await sender.Send(
                new GetDeliverySlotsQuery(
                    period,
                    from,
                    to,
                    searchTerm ?? string.Empty,
                    Bearer(httpContext)),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<IReadOnlyList<DeliverySlotResponse>>(StatusCodes.Status200OK, "application/json")
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Routing);
    }

    private static string Bearer(HttpContext httpContext)
    {
        string raw = httpContext.Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        return raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? raw[prefix.Length..].Trim()
            : raw.Trim();
    }
}
