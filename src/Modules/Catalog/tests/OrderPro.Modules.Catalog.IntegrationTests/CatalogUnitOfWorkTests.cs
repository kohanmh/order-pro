using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Infrastructure.Database;
using OrderPro.Modules.Catalog.Infrastructure.Database.Commands;

namespace OrderPro.Modules.Catalog.IntegrationTests;

public sealed class CatalogUnitOfWorkTests
{
    [Fact]
    public async Task DbContext_blocks_every_direct_save_overload()
    {
        using CatalogDbContext catalog = CreateContext();
        DbContext context = catalog;
        CancellationToken token = TestContext.Current.CancellationToken;

        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges(false));
        await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync(token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync(false, token));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UnitOfWork_preserves_result_mapping(bool? concurrencyFailure)
    {
        var interceptor = new SaveInterceptor(concurrencyFailure);
        using CatalogDbContext context = CreateContext(interceptor);
        var unitOfWork = new CatalogUnitOfWork(context);
        var concurrency = Error.Conflict("Catalog.Concurrency", "Concurrency conflict.");
        var conflict = Error.Conflict("Catalog.Conflict", "Write conflict.");
        CancellationToken token = TestContext.Current.CancellationToken;

        Result result = await unitOfWork.SaveAsync(concurrency, conflict, token);

        Assert.Equal(1, interceptor.SaveCount);
        Assert.Equal(token, interceptor.Token);
        if (concurrencyFailure is null)
        {
            Assert.True(result.IsSuccess);
        }
        else
        {
            Assert.Equal(concurrencyFailure.Value ? concurrency : conflict, result.Error);
        }
    }

    private static CatalogDbContext CreateContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<CatalogDbContext>()
            .UseSqlServer("Server=localhost;Database=ModelOnly;Integrated Security=True;TrustServerCertificate=True")
            .AddInterceptors(interceptors)
            .Options);

    private sealed class SaveInterceptor(bool? concurrencyFailure) : SaveChangesInterceptor
    {
        public int SaveCount { get; private set; }
        public CancellationToken Token { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            SaveCount++;
            Token = cancellationToken;
            return concurrencyFailure switch
            {
                true => throw new DbUpdateConcurrencyException(),
                false => throw new DbUpdateException(),
                null => ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(1))
            };
        }
    }
}
