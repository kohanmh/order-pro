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

        IReadOnlyList<CoverageVertex> vertices = request.Vertices;
        if (vertices[0] == vertices[^1])
        {
            vertices = vertices.Take(vertices.Count - 1).ToArray();
        }

        if (vertices.Count < 3 || vertices.Distinct().Count() != vertices.Count)
        {
            return Task.FromResult(Result.Failure(Error.Problem("Coverage.InvalidPolygon", "محدوده باید حداقل سه نقطهٔ متفاوت داشته باشد.")));
        }

        string[] coordinates = [.. vertices.Select(vertex =>
            string.Create(CultureInfo.InvariantCulture, $"{vertex.Longitude} {vertex.Latitude}"))];
        string ring = string.Join(',', coordinates);

        return coverage.SaveAsync(request.BranchId, request.Actor,
            JsonSerializer.Serialize(vertices, Json), $"POLYGON(({ring},{coordinates[0]}))", request.Publish, cancellationToken);
    }
}
