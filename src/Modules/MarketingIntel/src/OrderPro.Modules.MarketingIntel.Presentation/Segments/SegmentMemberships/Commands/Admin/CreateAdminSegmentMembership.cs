using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class CreateAdminSegmentMembership : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("intelligence/admin/segment-memberships", async (
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new AddSegmentMemberCommand(
                    body.SegmentId,
                    body.UserId,
                    body.CustomerId,
                    body.Reason,
                    body.ValidFromUtc,
                    body.ValidToUtc),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.RunSegments)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public Guid SegmentId { get; init; }
        public Guid UserId { get; init; }
        public Guid? CustomerId { get; init; }
        public string? Reason { get; init; }
        public DateTime? ValidFromUtc { get; init; }
        public DateTime? ValidToUtc { get; init; }
    }
}
