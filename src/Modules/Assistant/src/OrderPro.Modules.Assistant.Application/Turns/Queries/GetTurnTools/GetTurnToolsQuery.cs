using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Turns.Queries.GetTurnTools;

public sealed record TurnToolCall(string Name, string Arguments, string Result);

public sealed record TurnToolsResponse(Guid TurnId, string RequestId, IReadOnlyList<TurnToolCall> Tools);

public sealed record GetTurnToolsQuery(Guid Id, Guid UserId) : IQuery<TurnToolsResponse>;
