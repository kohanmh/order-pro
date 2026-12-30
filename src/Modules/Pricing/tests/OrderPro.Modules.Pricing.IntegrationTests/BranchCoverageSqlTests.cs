using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.VendorBranches.Commands.SaveBranchCoverage;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.MatchBranchCoverage;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.Modules.Pricing.Infrastructure.Database;
using OrderPro.Modules.Pricing.Infrastructure.Database.Commands;
using OrderPro.Modules.Pricing.Infrastructure.VendorBranches;

namespace OrderPro.Modules.Pricing.IntegrationTests;

public sealed class BranchCoverageSqlTests
{
    [Fact]
    public async Task Concurrent_publications_allow_one_overlap_winner_and_boundary_stays_ambiguous()
    {
        await using PricingProviderSqlTests.DatabaseFixture fixture = await PricingProviderSqlTests.DatabaseFixture.CreateAsync();
        string database = fixture.Connection;
        CancellationToken ct = TestContext.Current.CancellationToken;
        DbContextOptions<PricingDbContext> options = fixture.PricingOptions;
        var clock = new TestClock();
        var vendor = Vendor.Create("Coverage QA", Guid.NewGuid().ToString("N"), clock.UtcNow);
        var anotherVendor = Vendor.Create("Other Coverage QA", Guid.NewGuid().ToString("N"), clock.UtcNow);
        VendorBranch first = VendorBranch.Create(vendor.Id, "One", "A").Value;
        VendorBranch second = VendorBranch.Create(vendor.Id, "Two", "B").Value;
        VendorBranch independent = VendorBranch.Create(anotherVendor.Id, "Independent", "C").Value;

        await using var setup = new PricingDbContext(options);
        await setup.Database.MigrateAsync(ct);
        setup.Set<Vendor>().AddRange(vendor, anotherVendor);
        setup.Set<VendorBranch>().AddRange(first, second, independent);
        await new PricingUnitOfWork(setup).SaveChangesAsync(ct);
        try
        {
            const string west = "POLYGON ((51 35,52 35,52 36,51 36,51 35))";
            const string east = "POLYGON ((52 35,53 35,53 36,52 36,52 35))";
            const string selfIntersection = "POLYGON ((51 35,52 36,51 36,52 35,51 35))";
            const string zeroArea = "POLYGON ((51 35,52 35,53 35,51 35))";
            var actor = Guid.NewGuid();

            using ServiceProvider queryServices = PricingQueryTestServices.Create(new DbConnectionFactory(database), database, clock);
            async Task<Result> SaveAsync(Guid id, string shape, bool publish)
            {
                await using AsyncServiceScope scope = queryServices.CreateAsyncScope();
                return await scope.ServiceProvider.GetRequiredService<IBranchCoverageWriter>().SaveAsync(id, actor, "[]", shape, publish, ct);
            }

            var match = new MatchBranchCoverageQueryHandler(queryServices.GetRequiredService<IVendorBranchQueryRepository>());
            async Task<BranchCoverageMatchResponse> FindAsync(decimal longitude, decimal latitude)
            {
                Result<IReadOnlyList<BranchCoverageMatchResponse>> result =
                    await match.Handle(new MatchBranchCoverageQuery(longitude, latitude), ct);
                return Assert.Single(result.Value, row => row.VendorId == vendor.Id);
            }

            Assert.True((await SaveAsync(first.Id, west, publish: false)).IsSuccess);
            Assert.Equal(0, (await FindAsync(51.5m, 35.5m)).CandidateCount);
            var command = new SaveBranchCoverageCommandHandler(queryServices.GetRequiredService<IBranchCoverageWriter>());
            Result duplicate = await command.Handle(new SaveBranchCoverageCommand(first.Id, actor,
                [new(51, 35), new(52, 35), new(52, 35), new(51, 36)], true), ct);
            Assert.Equal("Coverage.InvalidPolygon", duplicate.Error.Code);
            Assert.Equal("Coverage.InvalidPolygon", (await SaveAsync(first.Id, selfIntersection, publish: true)).Error.Code);
            Assert.Equal("Coverage.InvalidPolygon", (await SaveAsync(first.Id, zeroArea, publish: false)).Error.Code);
            Result[] outcomes = await Task.WhenAll(SaveAsync(first.Id, west, publish: true), SaveAsync(second.Id, west, publish: true));
            Result rejected = Assert.Single(outcomes, outcome => outcome.IsFailure);
            Assert.Equal("Coverage.Overlap", rejected.Error.Code);
            Guid winner = outcomes[0].IsSuccess ? first.Id : second.Id;
            Guid other = outcomes[0].IsSuccess ? second.Id : first.Id;
            Assert.Equal(winner, (await FindAsync(51.5m, 35.5m)).BranchId);
            Assert.True((await SaveAsync(independent.Id, west, publish: true)).IsSuccess);
            Result<IReadOnlyList<BranchCoverageMatchResponse>> vendors = await match.Handle(new MatchBranchCoverageQuery(51.5m, 35.5m), ct);
            Assert.Equal(independent.Id, Assert.Single(vendors.Value, row => row.VendorId == anotherVendor.Id).BranchId);

            Assert.True((await SaveAsync(other, east, publish: true)).IsSuccess);
            BranchCoverageMatchResponse boundary = await FindAsync(52m, 35.5m);
            Assert.Equal(2, boundary.CandidateCount);
            Assert.Null(boundary.BranchId);
            Assert.Equal(other, (await FindAsync(52.5m, 35.5m)).BranchId);
            Assert.Equal(0, (await FindAsync(54m, 35.5m)).CandidateCount);
        }
        finally
        {
            await setup.Set<VendorBranch>().Where(branch => branch.VendorId == vendor.Id || branch.VendorId == anotherVendor.Id).ExecuteDeleteAsync(ct);
            await setup.Set<Vendor>().Where(row => row.Id == vendor.Id || row.Id == anotherVendor.Id).ExecuteDeleteAsync(ct);
        }
    }

    private sealed class TestClock : IDateTimeProvider
    {
        public DateTime Now => UtcNow;
        public DateTime UtcNow { get; } = new(2026, 12, 13, 0, 0, 0, DateTimeKind.Utc);
    }
}
