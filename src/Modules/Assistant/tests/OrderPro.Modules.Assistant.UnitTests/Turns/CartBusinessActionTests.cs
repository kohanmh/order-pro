using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.UnitTests.Turns;

public sealed class CartBusinessActionTests
{
    [Fact]
    public void Successful_tool_keeps_turn_completed_and_business_action_succeeded()
    {
        AgentTurn turn = Open();
        BusinessActionResult action = CartBusinessAction.Resolve(
            [new CartToolAttempt(true, false, """{"success":true}""")]);

        Assert.True(turn.Complete("به سبد اضافه شد", DateTime.UtcNow, action).IsSuccess);
        Assert.Equal(TurnStatus.Completed, turn.Status);
        Assert.Equal(nameof(BusinessActionStatus.Succeeded), turn.BusinessAction);
        Assert.Null(turn.ErrorCode);
    }

    [Fact]
    public void Failed_tool_does_not_fail_the_turn()
    {
        AgentTurn turn = Open();
        BusinessActionResult action = CartBusinessAction.Resolve(
            [new CartToolAttempt(false, false, """{"success":false,"message":"rejected"}""")]);

        Assert.True(turn.Complete("انجام نشد", DateTime.UtcNow, action).IsSuccess);
        Assert.Equal(TurnStatus.Completed, turn.Status);
        Assert.Equal(nameof(BusinessActionStatus.Failed), turn.BusinessAction);
        Assert.Equal(CartBusinessAction.AddProductFailed, turn.ErrorCode);
    }

    [Fact]
    public void Tool_timeout_is_a_failed_business_action()
    {
        BusinessActionResult action = CartBusinessAction.ClassifyFailure("""{"error":"timeout"}""");

        Assert.Equal(BusinessActionStatus.Failed, action.Status);
        Assert.Equal(CartBusinessAction.ToolTimeout, action.ErrorCode);
    }

    [Fact]
    public void Authorization_error_is_a_failed_business_action()
    {
        BusinessActionResult action = CartBusinessAction.ClassifyFailure("""{"status":403,"title":"Forbidden"}""");

        Assert.Equal(CartBusinessAction.AuthorizationFailed, action.ErrorCode);
    }

    [Fact]
    public void Inventory_error_is_a_failed_business_action()
    {
        BusinessActionResult action = CartBusinessAction.ClassifyFailure(
            """{"error":"Carts.InventoryForbidden","detail":"موجودی"}""");

        Assert.Equal(CartBusinessAction.InventoryFailed, action.ErrorCode);
    }

    [Fact]
    public void Validation_error_is_a_failed_business_action()
    {
        BusinessActionResult action = CartBusinessAction.ClassifyFailure("""{"title":"validation failed","status":422}""");

        Assert.Equal(CartBusinessAction.ValidationFailed, action.ErrorCode);
    }

    [Fact]
    public void Successful_retry_reports_the_later_success()
    {
        BusinessActionResult action = CartBusinessAction.Resolve(
        [
            new CartToolAttempt(false, false, """{"success":false}"""),
            new CartToolAttempt(true, false, """{"success":true}""")
        ]);

        Assert.Equal(BusinessActionStatus.Succeeded, action.Status);
        Assert.False(action.Replayed);
    }

    [Fact]
    public void Failed_retry_keeps_the_latest_failure()
    {
        BusinessActionResult action = CartBusinessAction.Resolve(
        [
            new CartToolAttempt(false, false, """{"success":false}"""),
            new CartToolAttempt(false, false, """{"error":"timeout"}""")
        ]);

        Assert.Equal(BusinessActionStatus.Failed, action.Status);
        Assert.Equal(CartBusinessAction.ToolTimeout, action.ErrorCode);
    }

    [Fact]
    public void Idempotency_replay_is_success_without_failing_the_turn()
    {
        AgentTurn turn = Open();
        string json = """{"success":true,"replayed":true,"cartId":"dddddddd-dddd-dddd-dddd-dddddddddddd"}""";
        BusinessActionResult action = CartBusinessAction.Resolve(
            [new CartToolAttempt(true, CartBusinessAction.IsReplay(json), json)]);

        Assert.True(action.Replayed);
        Assert.True(turn.Complete("قبلاً اضافه شده بود", DateTime.UtcNow, action).IsSuccess);
        Assert.Equal(TurnStatus.Completed, turn.Status);
        Assert.Equal(nameof(BusinessActionStatus.Succeeded), turn.BusinessAction);
        Assert.Null(turn.ErrorCode);
    }

    private static AgentTurn Open()
    {
        Result<AgentTurn> started = AgentTurn.Start(
            Guid.NewGuid(),
            "request-id-0123456789",
            "یک عدد اضافه کن",
            Guid.NewGuid(),
            DateTime.UtcNow);
        Assert.True(started.IsSuccess);
        return started.Value;
    }
}
