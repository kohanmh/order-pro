using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminAssignments;

public sealed record GetAdminAssignmentsQuery(Guid? DriverId) : IQuery<IReadOnlyList<AdminAssignmentResponse>>;
