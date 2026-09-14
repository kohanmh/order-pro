using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Customers.Application.Customers.Commands.ReplaceUserAccess;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetUserAccess;

public sealed record GetUserAccessQuery(Guid UserId) : IQuery<UserAccessResponse>;
