using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;

namespace OrderPro.Modules.SalesAi.Infrastructure.Database.Commands;

internal sealed class SalesAiUnitOfWork(SalesAiDbContext context) : EfUnitOfWork<SalesAiDbContext>(context), IUnitOfWork;
