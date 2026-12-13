using System.Globalization;
using System.Text.Json;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Commands.SaveBranchCoverage;

internal sealed class SaveBranchCoverageCommandHandler(IBranchCoverageWriter coverage)
    : ICommandHandler<SaveBranchCoverageCommand>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<Result> Handle(SaveBranchCoverageCommand request, CancellationToken cancellationToken)
    {
        if (request.Actor == Guid.Empty || request.Vertices is not { Count: >= 3 and <= 200 }
            || request.Vertices.Any(vertex => vertex is null
                || vertex.Longitude is < -180 or > 180 || vertex.Latitude is < -90 or > 90))
        {
            return Task.FromResult(Result.Failure(Error.Problem("Coverage.InvalidPolygon", "مختصات محدوده معتبر نیست.")));
        }

        string[] coordinates = [.. request.Vertices.Select(vertex =>
            string.Create(CultureInfo.InvariantCulture, $"{vertex.Longitude} {vertex.Latitude}"))];
        string ring = string.Join(',', coordinates);
        if (request.Vertices[0] != request.Vertices[^1])
        {
            ring = $"{ring},{coordinates[0]}";
        }

        return coverage.SaveAsync(request.BranchId, request.Actor,
            JsonSerializer.Serialize(request.Vertices, Json), $"POLYGON(({ring}))", request.Publish, cancellationToken);
    }
}
