using System.Reflection;
using Microsoft.EntityFrameworkCore;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;

public sealed record ModuleInboxHandlers<TDbContext>(Assembly Assembly) where TDbContext : DbContext
{
    public string ModuleName => typeof(TDbContext).Name;
}
