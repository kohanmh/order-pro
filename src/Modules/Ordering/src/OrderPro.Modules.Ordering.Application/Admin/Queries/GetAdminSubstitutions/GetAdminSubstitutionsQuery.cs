using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Shipments;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminSubstitutions;

public sealed record GetAdminSubstitutionsQuery() : IQuery<IReadOnlyList<ProductSubstitutionResponse>>;
