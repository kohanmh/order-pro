using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Queries;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class ExportAdminSegmentMembers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("intelligence/admin/segments/{id:guid}/export", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<Guid>> result = await sender.Send(
                new ListSegmentMembersQuery(id),
                cancellationToken);
            if (result.IsFailure)
            {
                return ApiResults.Problem(Result.Failure(result.Error));
            }

            string csv = "user_id\n" + string.Join('\n', result.Value.Select(item => item.ToString("D")));
            return Results.Text(csv, "text/csv");
        })
        .RequireAuthorization(Permissions.ExportAudience)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }
}
