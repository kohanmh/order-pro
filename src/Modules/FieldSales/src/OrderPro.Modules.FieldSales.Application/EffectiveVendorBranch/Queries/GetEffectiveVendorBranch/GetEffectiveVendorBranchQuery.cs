using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.Visitors;

namespace OrderPro.Modules.FieldSales.Application.EffectiveVendorBranch.Queries;

public sealed record GetEffectiveVendorBranchQuery(Guid SubjectId) : IQuery<EffectiveVendorBranchResponse>;
