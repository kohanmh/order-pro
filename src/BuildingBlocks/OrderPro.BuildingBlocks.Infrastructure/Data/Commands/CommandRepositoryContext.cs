using Microsoft.EntityFrameworkCore;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

/// <summary>Scoped input for command repositories. Only shared persistence can access the context.</summary>
public sealed class CommandRepositoryContext<TDbContext> where TDbContext : DbContext
{
    internal CommandRepositoryContext(TDbContext context) => Context = context;

    internal TDbContext Context { get; }
}
