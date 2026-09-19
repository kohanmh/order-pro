using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminExceptions;

public sealed record GetAdminExceptionsQuery() : IQuery<IReadOnlyList<AdminExceptionResponse>>;
