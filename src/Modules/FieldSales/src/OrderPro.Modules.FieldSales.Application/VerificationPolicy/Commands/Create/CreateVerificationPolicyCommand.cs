using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.Verification;

namespace OrderPro.Modules.FieldSales.Application.VerificationPolicy.Commands.Create;

public sealed record CreateVerificationPolicyCommand(
    string Name,
    bool GpsEnabled,
    int GpsMaxDistanceMeters,
    bool NfcEnabled,
    bool QrEnabled,
    string Mode,
    bool AllowSupervisorOverride,
    bool IsDefault) : ICommand<VisitVerificationPolicyResponse>;
