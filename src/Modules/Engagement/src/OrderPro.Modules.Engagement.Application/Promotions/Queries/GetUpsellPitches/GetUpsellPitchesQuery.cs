using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetUpsellPitches;

public sealed record UpsellPitchLineInput(Guid ProductId, string ProductName, int Quantity, long UnitPriceMinorUnits);

public sealed record GetUpsellPitchesQuery(IReadOnlyList<UpsellPitchLineInput> Lines)
    : IQuery<IReadOnlyList<UpsellPitchResponse>>;

public sealed record UpsellPitchResponse(
    Guid ProductId,
    string ProductName,
    int UsualQuantity,
    int TargetQuantity,
    int AdditionalQuantity,
    string CurrentReward,
    string TargetReward,
    long EstimatedSavingMinorUnits,
    DateTime ExpiresAtUtc);
