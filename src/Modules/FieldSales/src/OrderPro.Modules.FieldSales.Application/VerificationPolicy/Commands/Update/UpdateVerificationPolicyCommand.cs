using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.Verification;

namespace OrderPro.Modules.FieldSales.Application.VerificationPolicy.Commands.Update;

public sealed record UpdateVerificationPolicyCommand(
    Guid PolicyId,
    string Name,
    bool GpsEnabled,
    int GpsMaxDistanceMeters,
    bool NfcEnabled,
    bool QrEnabled,
    string Mode,
    bool AllowSupervisorOverride,
    bool IsDefault,
    string RowVersion) : ICommand<VisitVerificationPolicyResponse>;
