using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminAssignments;

namespace OrderPro.Modules.Ordering.Presentation.Admin;

internal sealed class GetAdminAssignments : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/assignments", async (
            Guid? driverId,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<AdminAssignmentResponse>> result =
                await sender.Send(new GetAdminAssignmentsQuery(driverId, searchTerm ?? string.Empty), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<IReadOnlyList<AdminAssignmentResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Admin);
    }
}
