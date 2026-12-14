using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.VendorBranches.Commands.SaveBranchCoverage;

namespace OrderPro.Modules.Pricing.UnitTests.VendorBranches;

public sealed class SaveBranchCoverageCommandTests
{
    [Fact]
    public async Task Repeated_vertices_are_rejected_before_the_polygon_is_saved()
    {
        var writer = new RecordingWriter();
        var handler = new SaveBranchCoverageCommandHandler(writer);

        Result result = await handler.Handle(new SaveBranchCoverageCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            [new(51, 35), new(52, 35), new(52, 35), new(51, 36)],
            true), CancellationToken.None);

        Assert.Equal("Coverage.InvalidPolygon", result.Error.Code);
        Assert.Null(writer.Wkt);
    }

    [Fact]
    public async Task A_closed_triangle_is_forwarded_without_choosing_a_branch()
    {
        var writer = new RecordingWriter();
        var handler = new SaveBranchCoverageCommandHandler(writer);
        var branchId = Guid.NewGuid();

        Result result = await handler.Handle(new SaveBranchCoverageCommand(
            branchId,
            Guid.NewGuid(),
            [new(51, 35), new(52, 35), new(52, 36), new(51, 35)],
            true), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(branchId, writer.BranchId);
        Assert.Equal("POLYGON((51 35,52 35,52 36,51 35))", writer.Wkt);
        Assert.True(writer.Publish);
    }

    [Fact]
    public async Task Same_vendor_overlap_reported_by_the_writer_is_kept()
    {
        var writer = new RecordingWriter
        {
            Result = Result.Failure(Error.Conflict("Coverage.Overlap", "محدوده با این شعب تداخل دارد: Two"))
        };
        var handler = new SaveBranchCoverageCommandHandler(writer);

        Result result = await handler.Handle(new SaveBranchCoverageCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            [new(51, 35), new(52, 35), new(52, 36)],
            true), CancellationToken.None);

        Assert.Equal("Coverage.Overlap", result.Error.Code);
        Assert.True(writer.Publish);
    }

    private sealed class RecordingWriter : IBranchCoverageWriter
    {
        public Guid BranchId { get; private set; }
        public string? Wkt { get; private set; }
        public bool Publish { get; private set; }
        public Result Result { get; init; } = Result.Success();

        public Task<Result> SaveAsync(
            Guid branchId, Guid actor, string vertices, string wkt, bool publish, CancellationToken cancellationToken)
        {
            BranchId = branchId;
            Wkt = wkt;
            Publish = publish;
            return Task.FromResult(Result);
        }
    }
}
