using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;

namespace OrderPro.Modules.Assistant.Infrastructure.Database.Commands;

internal sealed class AssistantUnitOfWork(AssistantDbContext context) : EfUnitOfWork<AssistantDbContext>(context), IUnitOfWork;
