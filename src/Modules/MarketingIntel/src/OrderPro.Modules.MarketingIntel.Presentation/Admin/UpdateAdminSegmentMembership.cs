using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Commands.Update;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class UpdateAdminSegmentMembership : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("intelligence/admin/segment-memberships/{id:guid}", async (
            Guid id,
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new UpdateSegmentMembershipCommand(
                    id,
                    body.SegmentId,
                    body.UserId,
                    body.CustomerId,
                    body.Reason,
                    body.ValidFromUtc,
                    body.ValidToUtc),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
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
