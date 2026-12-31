using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Finance.Domain.CreditReservations;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.Infrastructure.Finance;

internal sealed class CreditReservationRepository(CommandRepositoryContext<FinanceDbContext> session)
    : GenericCommandRepository<CreditReservation, Guid, FinanceDbContext>(session), ICreditReservationCommandRepository
{
}
