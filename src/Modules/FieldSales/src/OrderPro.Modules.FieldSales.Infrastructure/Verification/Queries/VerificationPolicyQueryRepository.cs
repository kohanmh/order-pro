using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.FieldSales.Application.Verification.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.Verification.Queries;

internal sealed partial class VerificationPolicyQueryRepository(IDapperQueryExecutor<FieldSalesQueryModule> executor) : IVerificationPolicyQueryRepository;
