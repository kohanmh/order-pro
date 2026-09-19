using System;
using System.Collections.Generic;
using System.Text;
using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Roles.Queries.All;

public sealed record GetAllRolesQuery() : IQuery<List<AllRoleItemResponse>>;



