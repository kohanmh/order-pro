using OrderPro.Modules.Ordering.Application.Methods.Queries.GetAllOrderMethods;

namespace OrderPro.Modules.Ordering.Presentation.Methods;

internal sealed class GetAllOrderMethods : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/methods/{kind}/all", async (
            string kind,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<OrderMethodLookupResponse>> result =
                await sender.Send(new GetAllOrderMethodsQuery(kind, searchTerm ?? ""), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerMethodsRead)
        .Produces<Result<IReadOnlyList<OrderMethodLookupResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Methods);
    }
}
