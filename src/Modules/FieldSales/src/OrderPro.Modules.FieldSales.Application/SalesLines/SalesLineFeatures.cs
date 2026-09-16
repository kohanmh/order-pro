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
using OrderPro.Modules.FieldSales.Domain.SalesLines;

namespace OrderPro.Modules.FieldSales.Application.SalesLines;

public sealed record SalesLineResponse(
    Guid Id,
    string Name,
    string Code,
    Guid? VendorBranchId,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    string RowVersion);

public sealed record SalesLineProductResponse(Guid Id, Guid SalesLineId, Guid ProductId);

public sealed record ReplaceSalesLineProductsResponse(Guid SalesLineId, int ProductCount);

internal static class SalesLineMapper
{
    internal static SalesLineResponse Map(SalesLine line) =>
        new(
            line.Id,
            line.Name,
            line.Code,
            line.VendorBranchId,
            line.IsActive,
            line.CreatedAtUtc,
            line.UpdatedAtUtc,
            Convert.ToBase64String(line.RowVersion ?? []));

    internal static SalesLineResponse Map(SalesLineRow row) =>
        new(
            row.Id,
            row.Name,
            row.Code,
            row.VendorBranchId,
            row.IsActive,
            row.CreatedAtUtc,
            row.UpdatedAtUtc,
            Convert.ToBase64String(row.RowVersion ?? []));

    internal sealed record SalesLineRow(
        Guid Id,
        string Name,
        string Code,
        Guid? VendorBranchId,
        bool IsActive,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc,
        byte[] RowVersion);
}

public sealed record GetSalesLinesQuery() : IQuery<IReadOnlyList<SalesLineResponse>>;

internal sealed class GetSalesLinesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetSalesLinesQuery, IReadOnlyList<SalesLineResponse>>
{
    public async Task<Result<IReadOnlyList<SalesLineResponse>>> Handle(
        GetSalesLinesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT l.Id, l.Name, l.Code, l.VendorBranchId, l.IsActive, l.CreatedAtUtc, l.UpdatedAtUtc, l.RowVersion
            FROM [fieldsales].SalesLines AS l
            ORDER BY l.Code;
            """;

        List<SalesLineMapper.SalesLineRow> rows =
            (await connection.QueryAsync<SalesLineMapper.SalesLineRow>(sql)).AsList();
        return rows.Select(row => SalesLineMapper.Map(row)).ToList();
    }
}

public sealed record GetSalesLineProductsQuery(Guid? SalesLineId) : IQuery<IReadOnlyList<SalesLineProductResponse>>;

internal sealed class GetSalesLineProductsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetSalesLineProductsQuery, IReadOnlyList<SalesLineProductResponse>>
{
    public async Task<Result<IReadOnlyList<SalesLineProductResponse>>> Handle(
        GetSalesLineProductsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT TOP (500) p.Id, p.SalesLineId, p.ProductId
            FROM [fieldsales].SalesLineProducts AS p
            WHERE (@SalesLineId IS NULL OR p.SalesLineId = @SalesLineId)
            ORDER BY p.SalesLineId, p.ProductId;
            """;

        List<SalesLineProductResponse> rows = (await connection.QueryAsync<SalesLineProductResponse>(
            sql,
            new { request.SalesLineId })).AsList();
        return rows;
    }
}

public sealed record CreateSalesLineCommand(string Name, string Code, Guid? VendorBranchId, bool IsActive)
    : ICommand<SalesLineResponse>;

internal sealed class CreateSalesLineCommandValidator : AbstractValidator<CreateSalesLineCommand>
{
    public CreateSalesLineCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
    }
}

internal sealed class CreateSalesLineCommandHandler(
    ISalesLineRepository salesLines,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateSalesLineCommand, SalesLineResponse>
{
    public async Task<Result<SalesLineResponse>> Handle(
        CreateSalesLineCommand request,
        CancellationToken cancellationToken)
    {
        Result<SalesLine> create = SalesLine.Create(request.Name, request.Code, request.VendorBranchId, clock.UtcNow);
        if (create.IsFailure)
        {
            return Result.Failure<SalesLineResponse>(create.Error);
        }

        SalesLine line = create.Value;
        Result configured = line.Configure(
            request.Name,
            request.Code,
            request.VendorBranchId,
            request.IsActive,
            clock.UtcNow);
        if (configured.IsFailure)
        {
            return Result.Failure<SalesLineResponse>(configured.Error);
        }

        if (await salesLines.IsCodeTakenAsync(line.Code, null, cancellationToken))
        {
            return Result.Failure<SalesLineResponse>(SalesLineErrors.CodeAlreadyExists);
        }

        salesLines.Insert(line);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            SalesLineErrors.CodeAlreadyExists,
            cancellationToken);

        return save.IsFailure ? Result.Failure<SalesLineResponse>(save.Error) : SalesLineMapper.Map(line);
    }
}

public sealed record UpdateSalesLineCommand(
    Guid SalesLineId,
    string Name,
    string Code,
    Guid? VendorBranchId,
    bool IsActive,
    string RowVersion) : ICommand<SalesLineResponse>;

internal sealed class UpdateSalesLineCommandValidator : AbstractValidator<UpdateSalesLineCommand>
{
    public UpdateSalesLineCommandValidator()
    {
        RuleFor(x => x.SalesLineId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

internal sealed class UpdateSalesLineCommandHandler(
    ISalesLineRepository salesLines,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateSalesLineCommand, SalesLineResponse>
{
    public async Task<Result<SalesLineResponse>> Handle(
        UpdateSalesLineCommand request,
        CancellationToken cancellationToken)
    {
        Result<byte[]> version = RowVersionParser.Parse(request.RowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<SalesLineResponse>(version.Error);
        }

        SalesLine? line = await salesLines.GetAsync(request.SalesLineId, cancellationToken);
        if (line is null)
        {
            return Result.Failure<SalesLineResponse>(SalesLineErrors.NotFound(request.SalesLineId));
        }

        Result configured = line.Configure(
            request.Name,
            request.Code,
            request.VendorBranchId,
            request.IsActive,
            clock.UtcNow);
        if (configured.IsFailure)
        {
            return Result.Failure<SalesLineResponse>(configured.Error);
        }

        if (await salesLines.IsCodeTakenAsync(line.Code, line.Id, cancellationToken))
        {
            return Result.Failure<SalesLineResponse>(SalesLineErrors.CodeAlreadyExists);
        }

        salesLines.SetOriginalRowVersion(line, version.Value);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            SalesLineErrors.CodeAlreadyExists,
            cancellationToken);

        return save.IsFailure ? Result.Failure<SalesLineResponse>(save.Error) : SalesLineMapper.Map(line);
    }
}

public sealed record ReplaceSalesLineProductsCommand(Guid SalesLineId, IReadOnlyList<Guid> ProductIds)
    : ICommand<ReplaceSalesLineProductsResponse>;

internal sealed class ReplaceSalesLineProductsCommandValidator : AbstractValidator<ReplaceSalesLineProductsCommand>
{
    public ReplaceSalesLineProductsCommandValidator()
    {
        RuleFor(x => x.SalesLineId).NotEmpty();
        RuleFor(x => x.ProductIds).NotNull();
    }
}

internal sealed class ReplaceSalesLineProductsCommandHandler(
    ISalesLineRepository salesLines,
    IUnitOfWork unitOfWork) : ICommandHandler<ReplaceSalesLineProductsCommand, ReplaceSalesLineProductsResponse>
{
    public async Task<Result<ReplaceSalesLineProductsResponse>> Handle(
        ReplaceSalesLineProductsCommand request,
        CancellationToken cancellationToken)
    {
        if (!await salesLines.ExistsAsync(request.SalesLineId, cancellationToken))
        {
            return Result.Failure<ReplaceSalesLineProductsResponse>(SalesLineErrors.NotFound(request.SalesLineId));
        }

        IReadOnlyList<SalesLineProduct> existing =
            await salesLines.GetProductsAsync(request.SalesLineId, cancellationToken);
        salesLines.RemoveProducts(existing);

        Guid[] productIds = request.ProductIds.Distinct().Where(id => id != Guid.Empty).ToArray();
        foreach (Guid productId in productIds)
        {
            salesLines.InsertProduct(SalesLineProduct.Create(request.SalesLineId, productId));
        }

        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<ReplaceSalesLineProductsResponse>(save.Error)
            : new ReplaceSalesLineProductsResponse(request.SalesLineId, productIds.Length);
    }
}
