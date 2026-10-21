using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class RecordCustomerScore : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("marketing-intel/scores", async (
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new RecordCustomerScoreCommand(body.UserId, body.ScoreName, body.Value, body.CustomerId),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public Guid UserId { get; init; }
        public Guid? CustomerId { get; init; }
        public string ScoreName { get; init; } = string.Empty;
        public decimal Value { get; init; }
    }
}
