using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class AddSegmentMember : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("marketing-intel/segments/{id:guid}/members", async (
            Guid id,
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new AddSegmentMemberCommand(
                    id,
                    body.UserId,
                    body.CustomerId,
                    body.Reason,
                    body.ValidFromUtc,
                    body.ValidToUtc),
                cancellationToken);
            return result.Match(membershipId => Results.Ok(new { id = membershipId }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public Guid UserId { get; init; }
        public Guid? CustomerId { get; init; }
        public string? Reason { get; init; }
        public DateTime? ValidFromUtc { get; init; }
        public DateTime? ValidToUtc { get; init; }
    }
}
