using System.Data.Common;
using Dapper;
using FluentValidation;
using MediatR;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Application.Visitors;

public sealed record VisitorProfileResponse(
    Guid Id,
    Guid UserId,
    string Code,
    Guid? SupervisorId,
    Guid? SalesLineId,
    Guid? VendorBranchId,
    bool IsActive,
    DateTime CreatedAtUtc,
    string RowVersion);

public sealed record VisitorMeResponse(
    Guid Id,
    string Code,
    Guid? SupervisorId,
    Guid? SalesLineId,
    Guid? VendorBranchId);

public sealed record VisitorAccessScopeResponse(
    bool IsFieldVisitor,
    bool IsCustomerMember,
    bool CanViewWallet,
    bool CanViewAllFinancials,
    bool CanViewAllOrders,
    IReadOnlyCollection<Guid> CustomerIds,
    IReadOnlyCollection<Guid> StoreIds);

public sealed record SalesLineScopeResponse(
    bool Restricted,
    Guid? SalesLineId,
    IReadOnlyCollection<Guid> ProductIds);

/// <summary>
/// Visitor catalog must call GET fieldsales/sales-line-scope and filter products client-side.
/// Empty ProductIds means unrestricted (Python parity). Use validate to check a candidate set.
/// </summary>
public sealed record ValidateSalesLineScopeResponse(
    bool Restricted,
    Guid? SalesLineId,
    IReadOnlyList<Guid> Allowed,
    IReadOnlyList<Guid> Denied);

public sealed record EffectiveVendorBranchResponse(Guid? VendorBranchId);




