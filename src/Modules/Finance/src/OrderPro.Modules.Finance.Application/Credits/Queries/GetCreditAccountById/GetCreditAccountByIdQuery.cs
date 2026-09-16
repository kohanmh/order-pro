using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccountById;

public sealed record GetCreditAccountByIdQuery(Guid Id) : IQuery<CreditAccountResponse>;
