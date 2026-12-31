using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.StoreSessions;

public sealed record OpenStoreSessionCommand(Guid SubjectId, Guid VisitId) : ICommand<StoreSessionOpenResult>;

public sealed record StoreSessionOpenResult(bool Forbidden, string Session, Guid VisitId, Guid CustomerId, Guid StoreId);
