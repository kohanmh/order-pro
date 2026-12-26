using OrderPro.Modules.Ordering.Application.Methods;
using OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethods;

namespace OrderPro.Modules.Ordering.Presentation.Methods;

internal sealed class GetAdminOrderMethods : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/methods/{kind}", async (
            string kind,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<OrderMethodResponse>> result =
                await sender.Send(
                    new GetOrderMethodsQuery(kind, false, searchTerm ?? string.Empty),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<IReadOnlyList<OrderMethodResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Methods);
    }
}
