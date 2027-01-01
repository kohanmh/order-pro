using MediatR;
using OrderPro.BuildingBlocks.Application;
using OrderPro.Modules.Assistant.Application.Retention.Commands.RunAssistantRetention;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Assistant;
using OrderPro.Modules.Assistant.Application.Abstractions.Llm;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Conversations.Queries;
using OrderPro.Modules.Assistant.Application.Memories.Queries;
using OrderPro.Modules.Assistant.Application.Messages.Queries;
using OrderPro.Modules.Assistant.Application.Turns.Queries;
using OrderPro.Modules.Assistant.Bootstrapper;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;
using OrderPro.Modules.Assistant.Infrastructure.Database;

namespace OrderPro.Modules.Assistant.IntegrationTests.Sql;

public sealed class AssistantSqlTests
{
    private const string Previous = "20261120051411_Create Database";
    private const string Current = "20270101044534_UnifyAssistantInfrastructure";
    public static bool HasSqlFixture => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASSISTANT_TEST_SQL"));

    [Fact(SkipUnless = nameof(HasSqlFixture), Skip = "Set ASSISTANT_TEST_SQL to an isolated loopback SQL Server master connection.")]
    public async Task Five_generic_repositories_and_all_query_ports_use_real_sql()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using SqlFixture fixture = await SqlFixture.CreateAsync(ct);
        await using ServiceProvider provider = BuildServices(fixture);
        DateTime now = new(2026, 12, 31, 12, 0, 0, DateTimeKind.Utc);
        Guid actor = Guid.NewGuid(), customer = Guid.NewGuid(), store = Guid.NewGuid();
        Conversation conversation = Conversation.Open(actor, customer, store, now).Value;
        conversation.SetTitle("fixture-title", now);
        AgentTurn turn = AgentTurn.Start(conversation.Id, "fixture-request-0001", "fixture-turn", Guid.NewGuid(), now).Value;
        ConversationMessage message = ConversationMessage.Write(conversation.Id, MessageRole.User, "fixture-body", now, turn.Id).Value;
        CustomerMemory memory = CustomerMemory.Propose(actor, customer, store, MemoryCategory.PreferredBrand, "fixture-memory", now).Value;
        var preview = CheckoutPreview.Issue(Guid.NewGuid(), actor, "fixture-fingerprint", "{}", now, TimeSpan.FromMinutes(10));
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IServiceProvider sp = scope.ServiceProvider;
            sp.GetRequiredService<IConversationCommandRepository>().Add(conversation);
            sp.GetRequiredService<IAgentTurnCommandRepository>().Add(turn);
            sp.GetRequiredService<IConversationMessageCommandRepository>().Add(message);
            sp.GetRequiredService<ICustomerMemoryCommandRepository>().Add(memory);
            sp.GetRequiredService<ICheckoutPreviewCommandRepository>().Add(preview);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
        }
        Assert.Equal(1, Assert.IsType<int>(await fixture.ScalarAsync("SELECT COUNT(*) FROM [assistant].[Conversations] WHERE Id=@id", conversation.Id, ct)));
        Assert.Equal(1, Assert.IsType<int>(await fixture.ScalarAsync("SELECT COUNT(*) FROM [assistant].[AgentTurns] WHERE Id=@id", turn.Id, ct)));
        Assert.Equal(1, Assert.IsType<int>(await fixture.ScalarAsync("SELECT COUNT(*) FROM [assistant].[Messages] WHERE Id=@id", message.Id, ct)));
        Assert.Equal(1, Assert.IsType<int>(await fixture.ScalarAsync("SELECT COUNT(*) FROM [assistant].[CustomerMemories] WHERE Id=@id", memory.Id, ct)));
        Assert.Equal(1, Assert.IsType<int>(await fixture.ScalarAsync("SELECT COUNT(*) FROM [assistant].[CheckoutPreviews] WHERE Id=@id", preview.Id, ct)));
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IServiceProvider sp = scope.ServiceProvider;
            IConversationQueryRepository conversations = sp.GetRequiredService<IConversationQueryRepository>();
            IAgentTurnQueryRepository turns = sp.GetRequiredService<IAgentTurnQueryRepository>();
            IConversationMessageQueryRepository messages = sp.GetRequiredService<IConversationMessageQueryRepository>();
            ICustomerMemoryQueryRepository memories = sp.GetRequiredService<ICustomerMemoryQueryRepository>();
            Assert.Equal(conversation.Id, (await conversations.GetConversationAsync(conversation.Id, ct))!.Id);
            Assert.Equal(conversation.Id, (await conversations.GetOpenConversationAsync(actor, customer, store, ct))!.Id);
            Assert.Single(await conversations.ListConversationsByIdsAsync([conversation.Id], ct));
            Assert.Empty(await conversations.ListConversationsByIdsAsync([], ct));
            Assert.Equal(turn.Id, (await turns.GetTurnAsync(turn.Id, ct))!.Id);
            Assert.Equal(turn.Id, (await turns.GetTurnByRequestIdAsync(conversation.Id, turn.RequestId, ct))!.Id);
            Assert.Single(await turns.ListTurnsForConversationAsync(conversation.Id, ct));
            Assert.Single(await messages.ListMessagesForConversationAsync(conversation.Id, 200, ct));
            Assert.Single(await memories.ListCustomerMemoriesAsync(customer, store, now, ct));
            Assert.Single((await conversations.SearchConversationsAsync(1, 10, actor, customer, store, ConversationStatus.Open, "fixture-title", [], [], [], ct)).Items);
            Assert.Single((await conversations.SearchConversationsAsync(1, 10, null, null, null, null, "unmatched", [customer], [], [], ct)).Items);
            Assert.Single((await turns.SearchTurnsAsync(1, 10, conversation.Id, TurnStatus.Running, "fixture-turn", ct)).Items);
            Assert.Single((await turns.SearchTurnsAsync(1, 10, null, null, turn.Id.ToString(), ct)).Items);
            Assert.Single((await messages.SearchMessagesAsync(1, 10, conversation.Id, MessageRole.User, null, "fixture-body", ct)).Items);
            Assert.Single((await messages.SearchMessagesAsync(1, 10, null, null, null, "fixture-title", ct)).Items);
            Assert.Single((await memories.SearchMemoriesAsync(1, 10, customer, store, MemoryStatus.Proposed, "fixture-memory", [], [], [], ct)).Items);
            Assert.Single((await memories.SearchMemoriesAsync(1, 10, null, null, null, "unmatched", [], [store], [], ct)).Items);
            Assert.Empty((await conversations.SearchConversationsAsync(1, 10, null, Guid.NewGuid(), null, null, null, [], [], [], ct)).Items);
            Assert.Empty((await turns.SearchTurnsAsync(1, 10, Guid.NewGuid(), null, null, ct)).Items);
            Assert.Empty((await messages.SearchMessagesAsync(1, 10, Guid.NewGuid(), null, null, null, ct)).Items);
            Assert.Empty((await memories.SearchMemoriesAsync(1, 10, Guid.NewGuid(), null, null, null, [], [], [], ct)).Items);
            Assert.True((await sp.GetRequiredService<IAgentTurnCommandRepository>().GetTurnByRequestIdAsync(conversation.Id, turn.RequestId, ct))!.EnsureFingerprint("fixture-turn").IsSuccess);
            Assert.True((await sp.GetRequiredService<IAgentTurnCommandRepository>().GetTurnByRequestIdAsync(conversation.Id, turn.RequestId, ct))!.EnsureFingerprint("changed").IsFailure);
            Assert.True((await sp.GetRequiredService<ICheckoutPreviewCommandRepository>().GetCheckoutPreviewByTokenAsync(preview.Token, ct))!.ValidateForConfirm(preview.Token, preview.CartFingerprint, now).IsSuccess);
            (await sp.GetRequiredService<IConversationCommandRepository>().GetByIdAsync(conversation.Id, ct))!.SetTitle("fixture-updated", now.AddMinutes(1));
            Assert.True((await sp.GetRequiredService<IAgentTurnCommandRepository>().GetByIdAsync(turn.Id, ct))!.Complete("fixture-answer", now.AddMinutes(1)).IsSuccess);
            Assert.True((await sp.GetRequiredService<ICustomerMemoryCommandRepository>().GetByIdAsync(memory.Id, ct))!.Confirm(actor, now.AddMinutes(1)).IsSuccess);
            Assert.True((await sp.GetRequiredService<ICheckoutPreviewCommandRepository>().GetByIdAsync(preview.Id, ct))!.Consume(preview.Token, preview.CartFingerprint, now.AddMinutes(1)).IsSuccess);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
        }
        Assert.Equal("fixture-updated", await fixture.ScalarAsync("SELECT Title FROM [assistant].[Conversations] WHERE Id=@id", conversation.Id, ct));
        Assert.Equal("Completed", await fixture.ScalarAsync("SELECT Status FROM [assistant].[AgentTurns] WHERE Id=@id", turn.Id, ct));
        Assert.Equal("Confirmed", await fixture.ScalarAsync("SELECT Status FROM [assistant].[CustomerMemories] WHERE Id=@id", memory.Id, ct));
        Assert.NotNull(await fixture.ScalarAsync("SELECT ConsumedAtUtc FROM [assistant].[CheckoutPreviews] WHERE Id=@id", preview.Id, ct));
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IServiceProvider sp = scope.ServiceProvider;
            ICheckoutPreviewCommandRepository previews = sp.GetRequiredService<ICheckoutPreviewCommandRepository>();
            CheckoutPreview loaded = (await previews.GetByIdAsync(preview.Id, ct))!;
            Assert.True(loaded.AllowsOrderingReplay(preview.Token, preview.CartFingerprint));
            Assert.True(loaded.ValidateForConfirm(preview.Token, preview.CartFingerprint, now).IsFailure);
            await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction tx = await sp.GetRequiredService<AssistantDbContext>().Database.BeginTransactionAsync(ct);
            (await sp.GetRequiredService<IConversationCommandRepository>().GetByIdAsync(conversation.Id, ct))!.SetTitle("rolled-back", now);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
            await tx.RollbackAsync(ct);
        }
        Assert.Equal("fixture-updated", await fixture.ScalarAsync("SELECT Title FROM [assistant].[Conversations] WHERE Id=@id", conversation.Id, ct));
        await Assert.ThrowsAsync<SqlException>(() => fixture.TryReadPrincipalWriteAsync(ct));
        await DeleteAsync<ConversationMessage,IConversationMessageCommandRepository>(provider, message.Id, ct);
        await DeleteAsync<AgentTurn,IAgentTurnCommandRepository>(provider, turn.Id, ct);
        await DeleteAsync<CustomerMemory,ICustomerMemoryCommandRepository>(provider, memory.Id, ct);
        await DeleteAsync<CheckoutPreview,ICheckoutPreviewCommandRepository>(provider, preview.Id, ct);
        await DeleteAsync<Conversation,IConversationCommandRepository>(provider, conversation.Id, ct);
    }

    [Fact(SkipUnless = nameof(HasSqlFixture), Skip = "Set ASSISTANT_TEST_SQL to an isolated loopback SQL Server master connection.")]
    public async Task Additive_schema_is_current_and_rollback_protects_evidence()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using SqlFixture fixture = await SqlFixture.CreateAsync(ct);
        await using AssistantDbContext context = fixture.CreateContext();
        Assert.False(context.Database.HasPendingModelChanges());
        await fixture.SeedRollbackEvidenceAsync(ct);
        SqlException error = await Assert.ThrowsAsync<SqlException>(() => fixture.RunScriptAsync(Current + "_rollback.sql", ct));
        Assert.Equal(51000, error.Number);
        await fixture.RemoveRollbackEvidenceAsync(ct);
        await fixture.RunScriptAsync(Current + "_rollback.sql", ct);
        await fixture.RunScriptAsync(Current + "_idempotent.sql", ct);
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact(SkipUnless = nameof(HasSqlFixture), Skip = "Set ASSISTANT_TEST_SQL to an isolated loopback SQL Server master connection.")]
    public async Task Actual_turn_runner_replays_committed_result_without_repeating_the_model()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using SqlFixture fixture = await SqlFixture.CreateAsync(ct);
        var llm = new CountingLlm();
        await using ServiceProvider provider = BuildServices(fixture, services =>
        {
            services.AddSingleton<ICustomerStoreAccessApi, OpenCustomers>();
            services.AddSingleton<IIdentityRuntimeSettingsApi, OpenIdentity>();
            services.AddSingleton<IDateTimeProvider>(new FixedClock(new DateTime(2026, 12, 31, 12, 0, 0, DateTimeKind.Utc)));
            services.AddSingleton<IAssistantLlmClient>(llm);
            services.AddSingleton<IAssistantToolRegistry, NoTools>();
            services.AddSingleton<IAssistantRateLimiter, OpenLimiter>();
            services.AddSingleton<IClaimGuard, PassGuard>();
            services.AddSingleton<IAssistantAnalytics, NoopAnalytics>();
            services.AddSingleton<IAssistantOutbound, NoopOutbound>();
        });
        var request = new AssistantTurnRequest(Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), Guid.NewGuid(),
            "fixture-token", "fixture request", "fixture-replay-0001", true,
            Permissions: new HashSet<string>(StringComparer.Ordinal) { "customer-assistant:write" });
        AssistantTurnOutcome first;
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            Result<AssistantTurnOutcome> result = await scope.ServiceProvider.GetRequiredService<IAssistantTurnRunner>().RunAsync(request, ct);
            Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Description : null);
            first = result.Value;
            Assert.Equal("Completed", first.Status);
            Assert.False(first.Replayed);
        }
        int modelCalls = llm.Calls;
        Assert.True(modelCalls > 0);
        request = request with { ConversationId = first.ConversationId };
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            Result<AssistantTurnOutcome> result = await scope.ServiceProvider.GetRequiredService<IAssistantTurnRunner>().RunAsync(request, ct);
            Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Description : null);
            Assert.True(result.Value.Replayed);
            Assert.Equal(first.TurnId, result.Value.TurnId);
            Assert.Equal(first.Reply, result.Value.Reply);
        }
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            Result<AssistantTurnOutcome> conflict = await scope.ServiceProvider.GetRequiredService<IAssistantTurnRunner>().RunAsync(request with { Message = "changed message" }, ct);
            Assert.True(conflict.IsFailure);
            Assert.Equal(AssistantErrors.IdempotencyConflict.Code, conflict.Error.Code);
        }
        Assert.Equal(modelCalls, llm.Calls);
        Assert.Equal(1, Assert.IsType<int>(await fixture.ScalarAsync("SELECT COUNT(*) FROM [assistant].[AgentTurns] WHERE ConversationId=@id", first.ConversationId, ct)));
        Assert.Equal(2, Assert.IsType<int>(await fixture.ScalarAsync("SELECT COUNT(*) FROM [assistant].[Messages] WHERE ConversationId=@id", first.ConversationId, ct)));
    }

    [Theory(SkipUnless = nameof(HasSqlFixture), Skip = "Set ASSISTANT_TEST_SQL to an isolated loopback SQL Server master connection.")]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(10)]
    public async Task Parallel_same_request_key_preserves_single_business_turn_and_message(int contenders)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using SqlFixture fixture = await SqlFixture.CreateAsync(ct);
        await using ServiceProvider provider = BuildServices(fixture);
        DateTime now = new(2026, 12, 31, 12, 0, 0, DateTimeKind.Utc);
        Conversation conversation = Conversation.Open(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), now).Value;
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<IConversationCommandRepository>().Add(conversation);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
        }
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<bool>[] attempts = Enumerable.Range(0, contenders).Select(async _ =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IServiceProvider sp = scope.ServiceProvider;
            AgentTurn turn = AgentTurn.Start(conversation.Id, "fixture-parallel-01", "same", Guid.NewGuid(), now).Value;
            sp.GetRequiredService<IAgentTurnCommandRepository>().Add(turn);
            sp.GetRequiredService<IConversationMessageCommandRepository>().Add(ConversationMessage.Write(conversation.Id, MessageRole.User, "same", now, turn.Id).Value);
            await gate.Task.WaitAsync(ct);
            try
            {
                await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
                return true;
            }
            catch (CommandWriteException)
            {
                return false;
            }
        }).ToArray();
        gate.SetResult();
        Assert.Single(await Task.WhenAll(attempts), success => success);
        Assert.Equal(1, Assert.IsType<int>(await fixture.ScalarAsync("SELECT COUNT(*) FROM [assistant].[AgentTurns] WHERE ConversationId=@id", conversation.Id, ct)));
        Assert.Equal(1, Assert.IsType<int>(await fixture.ScalarAsync("SELECT COUNT(*) FROM [assistant].[Messages] WHERE ConversationId=@id", conversation.Id, ct)));
        await using AsyncServiceScope replayScope = provider.CreateAsyncScope();
        AgentTurn? replay = await replayScope.ServiceProvider.GetRequiredService<IAgentTurnCommandRepository>().GetTurnByRequestIdAsync(conversation.Id, "fixture-parallel-01", ct);
        Assert.NotNull(replay);
        Assert.True(replay.EnsureFingerprint("same").IsSuccess);
        Assert.True(replay.EnsureFingerprint("changed").IsFailure);
    }

    [Fact(SkipUnless = nameof(HasSqlFixture), Skip = "Set ASSISTANT_TEST_SQL to an isolated loopback SQL Server master connection.")]
    public async Task Actual_retention_handler_updates_stale_rows_and_deletes_only_eligible_history()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using SqlFixture fixture = await SqlFixture.CreateAsync(ct);
        DateTime now = new(2026, 12, 31, 12, 0, 0, DateTimeKind.Utc);
        DateTime old = now.AddDays(-200);
        Guid actor = Guid.NewGuid(), customer = Guid.NewGuid(), store = Guid.NewGuid();
        await using ServiceProvider provider = BuildServices(fixture, services =>
        {
            services.AddApplication([System.Reflection.Assembly.Load("OrderPro.Modules.Assistant.Application")]);
            services.AddSingleton<IDateTimeProvider>(new FixedClock(now));
        });
        Conversation closed = Conversation.Open(actor, customer, store, old).Value;
        closed.Close(old);
        Conversation stale = Conversation.Open(actor, customer, store, old).Value;
        Assert.True(stale.TryAcquireLease(old, TimeSpan.FromMinutes(1)).IsSuccess);
        AgentTurn historic = AgentTurn.Start(closed.Id, "fixture-closed-0001", "historic", Guid.NewGuid(), old).Value;
        Assert.True(historic.Complete("done", old).IsSuccess);
        AgentTurn orphan = AgentTurn.Start(stale.Id, "fixture-stale-0001", "orphan", Guid.NewGuid(), old).Value;
        ConversationMessage historicMessage = ConversationMessage.Write(closed.Id, MessageRole.User, "old", old, historic.Id).Value;
        ConversationMessage oldTool = ConversationMessage.WriteTool(stale.Id, orphan.Id, "fixture-tool", "fixture", "{}", "{}", old).Value;
        CustomerMemory rejected = CustomerMemory.Propose(actor, customer, store, MemoryCategory.PreferredBrand, "discard", old).Value;
        Assert.True(rejected.Reject(actor, old).IsSuccess);
        CustomerMemory active = CustomerMemory.Propose(actor, customer, store, MemoryCategory.PreferredBrand, "keep", old).Value;
        Assert.True(active.Confirm(actor, old).IsSuccess);
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IServiceProvider sp = scope.ServiceProvider;
            sp.GetRequiredService<IConversationCommandRepository>().Add(closed);
            sp.GetRequiredService<IConversationCommandRepository>().Add(stale);
            sp.GetRequiredService<IAgentTurnCommandRepository>().Add(historic);
            sp.GetRequiredService<IAgentTurnCommandRepository>().Add(orphan);
            sp.GetRequiredService<IConversationMessageCommandRepository>().Add(historicMessage);
            sp.GetRequiredService<IConversationMessageCommandRepository>().Add(oldTool);
            sp.GetRequiredService<ICustomerMemoryCommandRepository>().Add(rejected);
            sp.GetRequiredService<ICustomerMemoryCommandRepository>().Add(active);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
        }
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IServiceProvider sp = scope.ServiceProvider;
            Assert.Equal(orphan.Id, (await sp.GetRequiredService<IAgentTurnCommandRepository>().GetProcessingTurnAsync(stale.Id, ct))!.Id);
            Assert.Single(await sp.GetRequiredService<ICustomerMemoryCommandRepository>().ListActiveMemoriesAsync(customer, store, now, 10, ct));
            Assert.Single(await sp.GetRequiredService<ICustomerMemoryCommandRepository>().ListCustomerMemoriesAsync(customer, store, now, ct));
            Result<int> result = await sp.GetRequiredService<ISender>().Send(new RunAssistantRetentionCommand(), ct);
            Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Description : null);
            Assert.Equal(5, result.Value);
        }
        Assert.Equal("Failed", await fixture.ScalarAsync("SELECT Status FROM [assistant].[AgentTurns] WHERE Id=@id", orphan.Id, ct));
        Assert.Equal(DBNull.Value, await fixture.ScalarAsync("SELECT ProcessingToken FROM [assistant].[Conversations] WHERE Id=@id", stale.Id, ct));
        Assert.Null(await fixture.ScalarAsync("SELECT Id FROM [assistant].[Conversations] WHERE Id=@id", closed.Id, ct));
        Assert.Null(await fixture.ScalarAsync("SELECT Id FROM [assistant].[AgentTurns] WHERE Id=@id", historic.Id, ct));
        Assert.Null(await fixture.ScalarAsync("SELECT Id FROM [assistant].[Messages] WHERE Id=@id", historicMessage.Id, ct));
        Assert.Null(await fixture.ScalarAsync("SELECT Id FROM [assistant].[Messages] WHERE Id=@id", oldTool.Id, ct));
        Assert.Null(await fixture.ScalarAsync("SELECT Id FROM [assistant].[CustomerMemories] WHERE Id=@id", rejected.Id, ct));
        Assert.Equal("Confirmed", await fixture.ScalarAsync("SELECT Status FROM [assistant].[CustomerMemories] WHERE Id=@id", active.Id, ct));
    }

    private sealed class CountingLlm : IAssistantLlmClient
    {
        public int Calls { get; private set; }
        public bool IsConfigured => true;
        public LlmCallTrace LastTrace { get; } = new(1, 1, 200, Model: "fixture");

        public Task<Result<LlmCompletion>> CompleteAsync(IReadOnlyList<LlmChatMessage> messages, IReadOnlyList<object> toolSchemas, TimeSpan timeout, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Result.Success(new LlmCompletion("fixture answer", [])));
        }
    }

    private sealed class NoTools : IAssistantToolRegistry
    {
        public IReadOnlyList<object> Schemas => [];
        public bool IsKnown(string name) => false;
        public bool IsMutating(string name) => false;
        public Task<Result<AssistantToolResult>> ExecuteAsync(string name, string argumentsJson, AssistantToolScope scope, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<Result<AssistantToolResult>> ExecuteAddProductsBatchAsync(IReadOnlyList<string> argumentsJson, AssistantToolScope scope, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
    private sealed class OpenCustomers : ICustomerStoreAccessApi
    {
        public Task<bool> IsStoreAccessibleAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<Result<IReadOnlyList<CustomerOrderableBranch>>> GetOrderableBranchesAsync(Guid userId, Guid customerId, Guid storeId, bool delegated = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CustomerOrderableBranch>>([]));
        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CustomerStorefrontAudienceLookup(
                CustomerStorefrontAudienceStatus.Accessible,
                new CustomerStorefrontAudience(customerId, storeId, [], [])));

        Task<bool> ICustomerStoreAccessApi.CanAccessStoreOrderHistoryAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<IReadOnlyList<Guid>>> ICustomerStoreAccessApi.GetOrderableVendorBranchIdsAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        bool delegated,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result> ICustomerStoreAccessApi.EnsurePricingScopeAsync(
        Guid? customerId,
        Guid? storeId,
        Guid userId,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<VendorBranchAccessRequestStatus?> ICustomerStoreAccessApi.GetLatestVendorBranchAccessRequestStatusAsync(
        Guid storeId,
        Guid customerId,
        Guid vendorId,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<bool> ICustomerStoreAccessApi.CanAccessFinancialScopeAsync(
        Guid userId,
        Guid customerId,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<CustomerDiscountAudienceLookup> ICustomerStoreAccessApi.GetDiscountAudienceAsync(
        Guid userId,
        Guid customerId,
        Guid? storeId,
        bool delegated,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<bool>> ICustomerStoreAccessApi.CheckStoreAccessAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<bool>> ICustomerStoreAccessApi.ValidateActiveResourceScopeAsync(
        Guid customerId, Guid? storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<CustomerStorefrontAudience>> ICustomerStoreAccessApi.GetStorefrontAudienceForUserAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<CustomerDiscountCategories>> ICustomerStoreAccessApi.GetDiscountCategoriesAsync(
        Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<VendorBranchAccessRequestStatus?>> ICustomerStoreAccessApi.LookupVendorBranchAccessRequestStatusAsync(
        Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class OpenIdentity : IIdentityRuntimeSettingsApi
    {
    }


    private sealed class FixedClock(DateTime utc) : IDateTimeProvider
    {
        public DateTime UtcNow => utc;
        public DateTime Now => utc;
    }

    private sealed class OpenLimiter : IAssistantRateLimiter
    {
        public Task<Result> ReserveTurnAsync(Guid userId, Guid customerId, CancellationToken cancellationToken) => Task.FromResult(Result.Success());
        public Task<Result> ReserveProviderAsync(CancellationToken cancellationToken) => Task.FromResult(Result.Success());
    }

    private sealed class PassGuard : IClaimGuard
    {
        public string Sanitize(string userText, string assistantText, ClaimEvidence evidence, string mode = "enforce") => assistantText;
    }

    private sealed class NoopAnalytics : IAssistantAnalytics
    {
        public Task RecordToolAsync(string toolName, string argumentsJson, string resultJson, Guid userId, Guid customerId, Guid storeId, string bearer, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class NoopOutbound : IAssistantOutbound
    {
        public Task<Result> NotifyOrderPlacedAsync(Guid userId, string ordersText, string bearer, CancellationToken cancellationToken) => Task.FromResult(Result.Success());
        public Task<Result> NotifyVisitFollowupAsync(Guid userId, string templateKey, string bearer, CancellationToken cancellationToken) => Task.FromResult(Result.Success());
    }

    private static ServiceProvider BuildServices(SqlFixture fixture, Action<IServiceCollection>? configure = null)
    {
        using var configuration = new ConfigurationManager();
        configuration["ConnectionStrings:ReadDatabase"] = fixture.ReadConnection;
        configuration["ConnectionStrings:WriteDatabase"] = fixture.WriteConnection;
        IServiceCollection services = new ServiceCollection().AddLogging();
        services.AddAssistantModule(configuration);
        configure?.Invoke(services);
        return services.BuildServiceProvider();
    }

    private static async Task DeleteAsync<TEntity,TRepository>(IServiceProvider provider, Guid id, CancellationToken ct)
        where TEntity : Entity<Guid>
        where TRepository : class, IGenericCommandRepository<TEntity, Guid>
    {
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            TRepository repository = scope.ServiceProvider.GetRequiredService<TRepository>();
            TEntity? entity = await repository.GetByIdAsync(id, ct);
            Assert.NotNull(entity);
            repository.Delete(entity);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
        }
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            Assert.Null(await scope.ServiceProvider.GetRequiredService<TRepository>().GetByIdAsync(id, ct));
        }
    }

    private sealed class SqlFixture(string masterConnection) : IAsyncDisposable
    {
        private readonly string _database = "AssistantTest_" + Guid.NewGuid().ToString("N");
        private readonly string _readLogin = "AssistantReader_" + Guid.NewGuid().ToString("N");
        private readonly string _readPassword = "MiFixtureAa!" + Guid.NewGuid().ToString("N");

        public string WriteConnection => new SqlConnectionStringBuilder(masterConnection) { InitialCatalog = _database }.ConnectionString;
        public string ReadConnection => new SqlConnectionStringBuilder(WriteConnection) { UserID = _readLogin, Password = _readPassword }.ConnectionString;

        [SuppressMessage("Reliability", "CA2000", Justification = "The guarded finally disposes a failed fixture; successful construction transfers ownership to the await using caller.")]
        public static async Task<SqlFixture> CreateAsync(CancellationToken ct)
        {
            var settings = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ASSISTANT_TEST_SQL")) { Pooling = false };
            Assert.Equal("master", settings.InitialCatalog);
            Assert.Matches("^127[.]0[.]0[.]1,[0-9]+$", settings.DataSource);
            SqlFixture? fixture = null;
            try
            {
                fixture = new(settings.ConnectionString);
                await using AssistantDbContext context = fixture.CreateContext();
                await context.GetService<IMigrator>().MigrateAsync(Previous, ct);
                await fixture.RunScriptAsync(Current + "_idempotent.sql", ct);
                await fixture.RunScriptAsync(Current + "_idempotent.sql", ct);
                await ExecuteAsync(settings.ConnectionString, $"CREATE LOGIN [{fixture._readLogin}] WITH PASSWORD = '{fixture._readPassword}'", ct);
                await ExecuteAsync(fixture.WriteConnection,
                    $"CREATE USER [{fixture._readLogin}] FOR LOGIN [{fixture._readLogin}]; GRANT SELECT ON SCHEMA::[assistant] TO [{fixture._readLogin}];", ct);
                SqlFixture ready = fixture;
                fixture = null;
                return ready;
            }
            finally
            {
                if (fixture is not null)
                {
                    await fixture.DisposeAsync();
                }
            }
        }

        public Task TryReadPrincipalWriteAsync(CancellationToken ct) => ExecuteAsync(ReadConnection,
            "UPDATE [assistant].[Conversations] SET Title = N'forbidden';", ct);

        public Task SeedRollbackEvidenceAsync(CancellationToken ct) => ExecuteAsync(WriteConnection,
            "INSERT INTO [assistant].[InboxMessages] (Id, Type, Content) VALUES (NEWID(), N'fixture', N'{}');", ct);

        public Task RemoveRollbackEvidenceAsync(CancellationToken ct) => ExecuteAsync(WriteConnection,
            "DELETE FROM [assistant].[InboxMessages] WHERE Type = N'fixture';", ct);

        public AssistantDbContext CreateContext() => new(new DbContextOptionsBuilder<AssistantDbContext>()
            .UseSqlServer(WriteConnection, options => options.MigrationsHistoryTable("__EFMigrationsHistory", "assistant")).Options);

        [SuppressMessage("Security", "CA2100", Justification = "All fixture statements are fixed source literals. The optional row identifier is bound as a parameter.")]
        public async Task<object?> ScalarAsync(string sql, Guid? id, CancellationToken ct)
        {
            await using var connection = new SqlConnection(ReadConnection);
            await connection.OpenAsync(ct);
            await using SqlCommand command = connection.CreateCommand();
            command.CommandText = sql;
            if (id.HasValue)
            {
                command.Parameters.AddWithValue("@id", id.Value);
            }
            return await command.ExecuteScalarAsync(ct);
        }

        [SuppressMessage("Security", "CA2100", Justification = "Statements are checked-in migration scripts executed only on a named disposable fixture database.")]
        public async Task RunScriptAsync(string name, CancellationToken ct)
        {
            DirectoryInfo? root = new(AppContext.BaseDirectory);
            while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx")))
            {
                root = root.Parent;
            }
            Assert.NotNull(root);
            string script = await File.ReadAllTextAsync(Path.Combine(root.FullName, "scripts", "migrations", "Assistant", name), ct);
            await using var connection = new SqlConnection(WriteConnection);
            await connection.OpenAsync(ct);
            foreach (string batch in Regex.Split(script, "^GO\\s*$", RegexOptions.Multiline, TimeSpan.FromSeconds(1)))
            {
                if (string.IsNullOrWhiteSpace(batch))
                {
                    continue;
                }
                await using SqlCommand command = connection.CreateCommand();
                command.CommandText = batch;
                await command.ExecuteNonQueryAsync(ct);
            }
        }

        public async ValueTask DisposeAsync() => await ExecuteAsync(masterConnection,
            $"IF DB_ID(N'{_database}') IS NOT NULL BEGIN ALTER DATABASE [{_database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_database}]; END; " +
            $"IF SUSER_ID(N'{_readLogin}') IS NOT NULL DROP LOGIN [{_readLogin}];", CancellationToken.None);

        [SuppressMessage("Security", "CA2100", Justification = "Fixture DDL uses only generated identifiers and a generated disposable login password.")]
        private static async Task ExecuteAsync(string connectionString, string sql, CancellationToken ct)
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync(ct);
            await using SqlCommand command = connection.CreateCommand();
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync(ct);
        }
    }
}
