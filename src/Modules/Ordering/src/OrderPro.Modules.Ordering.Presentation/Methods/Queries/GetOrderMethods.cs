using OrderPro.Modules.Ordering.Application.Methods;
using OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethods;

namespace OrderPro.Modules.Ordering.Presentation.Methods;

internal sealed class GetOrderMethods : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/methods/{kind}", async (
            string kind,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<OrderMethodResponse>> result =
                await sender.Send(new GetOrderMethodsQuery(kind, true), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerMethodsRead)
        .Produces<Result<IReadOnlyList<OrderMethodResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Methods);
    }
}
