using System.Reflection;
using System.Security.Claims;
using Dapper;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Categories.Commands.ArchiveCategory;
using OrderPro.Modules.Catalog.Application.Categories.Commands.CreateCategory;
using OrderPro.Modules.Catalog.Domain;
using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.Modules.Catalog.Testing;

namespace OrderPro.Modules.Catalog.IntegrationTests;

public sealed partial class CatalogProductFlowsSqlTests
{
    [Fact]
    public async Task All_catalog_keyed_handlers_replay_actor_bound_pre_migration_sql_receipts()
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        CancellationToken ct = catalog.Token;
        Type[] handlers = [.. System.Reflection.Assembly.Load("OrderPro.Modules.Catalog.Application").GetTypes()
            .Where(type => CatalogReceiptVectors.Fingerprints.ContainsKey(type.Name))];
        Assert.Equal(24, handlers.Length);

        await using (AsyncServiceScope scope = catalog.Services.CreateAsyncScope())
        {
            Category category = Category.Create(CatalogReceiptVectors.ResourceId, "Historical category", "history", null, DateTime.UnixEpoch).Value;
            scope.ServiceProvider.GetRequiredService<ICategoryCommandRepository>().Add(category);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
        }

        await catalog.ReadAsync(async db =>
        {
            await db.Database.GetDbConnection().ExecuteAsync(new CommandDefinition("""
                INSERT INTO catalog.IdempotencyRecords
                    (Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint, ResourceId, Result, ResultVersion, CreatedAtUtc, CompletedAtUtc)
                VALUES (@Id, 'catalog-mutation', 'global', @Key, @Fingerprint, @ResourceId, @Payload, 1, @CreatedAtUtc, @CompletedAtUtc)
                """, handlers.Select(handler => new
                {
                    Id = Guid.NewGuid(), Key = handler.Name, Fingerprint = CatalogReceiptVectors.Fingerprints[handler.Name],
                    CatalogReceiptVectors.ResourceId, Payload = """{"legacy":true}""", CreatedAtUtc = DateTime.UnixEpoch, CompletedAtUtc = DateTime.UnixEpoch.AddMinutes(1)
                }).ToArray(), cancellationToken: ct));
        });

        string[] original = await SnapshotAsync();
        foreach (Type handler in handlers)
        {
            Result replay = await SendHistoricalAsync(handler, CatalogReceiptVectors.ActorId, changed: false);
            Assert.True(replay.IsSuccess, $"{handler.Name}: {replay.Error.Code}");
            if (replay is Result<Guid> identifier)
            {
                Assert.Equal(CatalogReceiptVectors.ResourceId, identifier.Value);
            }
            if (replay is Result<ArchiveCategoryResponse> archived)
            {
                Assert.Equal(0, archived.Value.ArchivedCount);
            }

            Result conflict = await SendHistoricalAsync(handler, CatalogReceiptVectors.ActorId, changed: true);
            Assert.True(conflict.Error == CatalogErrors.IdempotencyConflict, $"{handler.Name}: {conflict.Error.Code}");
            Assert.Equal(CatalogErrors.IdempotencyConflict,
                (await SendHistoricalAsync(handler, "22222222-3333-4444-5555-666666666666", changed: false)).Error);
        }

        Assert.Equal(original, await SnapshotAsync());
        Assert.Equal(0, catalog.ImageMoves);

        async Task<Result> SendHistoricalAsync(Type handler, string actor, bool changed)
        {
            await using AsyncServiceScope scope = catalog.Services.CreateAsyncScope();
            IHttpContextAccessor accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
            HttpContext? previous = accessor.HttpContext;
            accessor.HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", actor)], "fixture"))
            };

            try
            {
                // Vectors use pre-HTTP synthetic field values. Activate the production MediatR
                // handler directly here; valid HTTP requests exercise the pipeline in the endpoint suite.
                MethodInfo handle = handler.GetMethod("Handle")!;
                Type contract = Assert.Single(handler.GetInterfaces(), type => type.IsGenericType &&
                    type.GetGenericTypeDefinition() == typeof(IRequestHandler<,>));
                object instance = scope.ServiceProvider.GetRequiredService(contract);
                object command = CatalogReceiptVectors.Command(handle.GetParameters()[0].ParameterType, $" {handler.Name} ", changed);
                Task task = Assert.IsAssignableFrom<Task>(handle.Invoke(instance, [command, ct]));
                await task;
                return Assert.IsAssignableFrom<Result>(task.GetType().GetProperty("Result")!.GetValue(task));
            }
            finally
            {
                accessor.HttpContext = previous;
            }
        }

        async Task<string[]> SnapshotAsync()
        {
            string[] snapshot = [];
            await catalog.ReadAsync(async db =>
            {
                Assert.Empty(await db.Set<Brand>().ToListAsync(ct));
                Assert.Empty(await db.Set<Product>().ToListAsync(ct));
                Assert.Empty(await db.Set<ProductImage>().ToListAsync(ct));
                Assert.Empty(await db.Set<TaxRate>().ToListAsync(ct));
                Assert.Empty(await db.Set<HomepageSection>().ToListAsync(ct));
                Assert.Empty(await db.Set<OutboxMessage>().ToListAsync(ct));
                Category category = await db.Set<Category>().AsNoTracking().SingleAsync(row => row.Id == CatalogReceiptVectors.ResourceId, ct);
                Assert.True(category.IsActive);
                List<IdempotencyRecord> rows = await db.Set<IdempotencyRecord>().AsNoTracking().OrderBy(row => row.IdempotencyKey).ToListAsync(ct);
                Assert.Equal(24, rows.Count);
                snapshot = [Convert.ToHexString(category.RowVersion), .. rows.Select(row =>
                    $"{row.Id}|{row.OperationName}|{row.ScopeKey}|{row.IdempotencyKey}|{row.Fingerprint}|{row.ResourceId}|{row.ResultVersion}|{row.Result}|{row.CreatedAtUtc:O}|{row.CompletedAtUtc:O}|{row.ExpiresAtUtc:O}")];
            });
            return snapshot;
        }
    }

    [Fact]
    public async Task Category_archive_keeps_v1_resource_and_reports_only_newly_archived_count()
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        CancellationToken ct = catalog.Token;
        Guid parent = (await catalog.SendAsync(new CreateCategoryCommand(
            "Parent", "receipt-parent", null, null, 0, null, true, [], [], "receipt-parent"))).Value;
        Guid child = (await catalog.SendAsync(new CreateCategoryCommand(
            "Child", "receipt-child", parent, null, 0, null, true, [], [], "receipt-child"))).Value;

        string version = "";
        await catalog.ReadAsync(async db =>
            version = Convert.ToBase64String((await db.Set<Category>().AsNoTracking().SingleAsync(row => row.Id == parent, ct)).RowVersion));
        var command = new ArchiveCategoryCommand(parent, version, "receipt-archive");
        Assert.Equal(2, (await SendAsync(command)).Value.ArchivedCount);
        (Guid Id, DateTime? Completed, string RowVersion) before = await VerifyArchiveAsync();
        Assert.Equal(0, (await SendAsync(command)).Value.ArchivedCount);
        Assert.Equal(before, await VerifyArchiveAsync());

        async Task<Result<ArchiveCategoryResponse>> SendAsync(ArchiveCategoryCommand request)
        {
            await using AsyncServiceScope scope = catalog.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, ct);
        }

        async Task<(Guid Id, DateTime? Completed, string Version)> VerifyArchiveAsync()
        {
            (Guid Id, DateTime? Completed, string Version) state = default;
            await catalog.ReadAsync(async db =>
            {
                Category[] categories = await db.Set<Category>().AsNoTracking()
                    .Where(row => row.Id == parent || row.Id == child).ToArrayAsync(ct);
                Assert.Equal(2, categories.Length);
                Assert.All(categories, category => Assert.False(category.IsActive));
                IdempotencyRecord receipt = await db.Set<IdempotencyRecord>().AsNoTracking()
                    .SingleAsync(row => row.IdempotencyKey == command.IdempotencyKey, ct);
                Assert.Equal((1, (Guid?)parent), (receipt.ResultVersion, receipt.ResourceId));
                Assert.Null(receipt.Result);
                Assert.NotNull(receipt.CompletedAtUtc);
                state = (receipt.Id, receipt.CompletedAtUtc,
                    Convert.ToHexString(categories.Single(category => category.Id == parent).RowVersion));
            });
            return state;
        }
    }
}
