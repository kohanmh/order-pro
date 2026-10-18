using System;
using System.Collections.Generic;
using System.Text;
using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Commands.Assign;

public sealed record AssignRouteVerificationPolicyCommand(Guid RouteId, Guid? VerificationPolicyId)
    : ICommand<SalesRouteResponse>;
