using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminAssignments;

public sealed record GetAdminAssignmentsQuery(Guid? DriverId) : IQuery<IReadOnlyList<AdminAssignmentResponse>>;
