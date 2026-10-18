using System.Data.Common;
using Dapper;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Concurrency;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.Verification;

namespace OrderPro.Modules.FieldSales.Application.Verification;

public sealed record VisitVerificationPolicyResponse(
    Guid Id,
    string Name,
    bool IsDefault,
    bool GpsEnabled,
    int GpsMaxDistanceMeters,
    bool NfcEnabled,
    bool QrEnabled,
    string Mode,
    bool AllowSupervisorOverride,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    string RowVersion);

internal static class VerificationPolicyMapper
{
    internal static VisitVerificationPolicyResponse Map(VisitVerificationPolicy policy) =>
        new(
            policy.Id,
            policy.Name,
            policy.IsDefault,
            policy.GpsEnabled,
            policy.GpsMaxDistanceMeters,
            policy.NfcEnabled,
            policy.QrEnabled,
            policy.Mode.ToString(),
            policy.AllowSupervisorOverride,
            policy.CreatedAtUtc,
            policy.UpdatedAtUtc,
            Convert.ToBase64String(policy.RowVersion ?? []));

    internal static VisitVerificationPolicyResponse Map(PolicyRow row) =>
        new(
            row.Id,
            row.Name,
            row.IsDefault,
            row.GpsEnabled,
            row.GpsMaxDistanceMeters,
            row.NfcEnabled,
            row.QrEnabled,
            row.Mode,
            row.AllowSupervisorOverride,
            row.CreatedAtUtc,
            row.UpdatedAtUtc,
            Convert.ToBase64String(row.RowVersion ?? []));

    internal sealed record PolicyRow(
        Guid Id,
        string Name,
        bool IsDefault,
        bool GpsEnabled,
        int GpsMaxDistanceMeters,
        bool NfcEnabled,
        bool QrEnabled,
        string Mode,
        bool AllowSupervisorOverride,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc,
        byte[] RowVersion);
}






