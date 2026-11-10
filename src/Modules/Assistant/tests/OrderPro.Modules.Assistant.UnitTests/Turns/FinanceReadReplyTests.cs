using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.UnitTests.Turns;

public sealed class FinanceReadReplyTests
{
    private const string RealFinance = """
        {
          "success": true,
          "source": "finance.wallet+finance.credit-account",
          "wallet": { "balanceMinorUnits": 250000 },
          "credit": { "limitMinorUnits": 1000000, "availableMinorUnits": 400000 }
        }
        """;

    [Fact]
    public void Real_credit_and_wallet_come_from_the_tool()
    {
        FinanceRead read = FinanceReadReply.Compose(RealFinance);

        Assert.Equal("finance.wallet+finance.credit-account", read.Source);
        Assert.True(FinanceReadReply.ShowsOnlyToolAmounts(read.Text, 250000, 400000));
        Assert.DoesNotContain("999999", read.Text, StringComparison.Ordinal);
        Assert.False(FinanceReadReply.IsUnsafe(read.Text));
    }

    [Fact]
    public void Insufficient_credit_is_stated_from_the_real_zero_balance()
    {
        FinanceRead read = FinanceReadReply.Compose(
            """
            {
              "success": true,
              "source": "finance.wallet+finance.credit-account",
              "wallet": { "balanceMinorUnits": 250000 },
              "credit": { "limitMinorUnits": 1000000, "availableMinorUnits": 0 }
            }
            """);

        Assert.Contains("اعتبار کافی نیست", read.Text, StringComparison.Ordinal);
        Assert.Contains("0", read.Text, StringComparison.Ordinal);
        Assert.Contains("250000", read.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Tool_timeout_does_not_invent_an_amount()
    {
        FinanceRead read = FinanceReadReply.Compose(
            """{"success":false,"source":"finance.wallet+finance.credit-account","detail":"timeout"}""");

        Assert.Equal(FinanceReadReply.Unavailable, read.Text);
        Assert.Contains("finance.wallet", read.Source, StringComparison.Ordinal);
        Assert.False(read.HasAmounts);
    }

    [Fact]
    public void Tool_unauthorized_does_not_invent_an_amount()
    {
        FinanceRead read = FinanceReadReply.Compose(
            """{"success":false,"source":"finance.wallet+finance.credit-account","title":"Unauthorized","status":401}""");

        Assert.Equal(FinanceReadReply.Unavailable, read.Text);
        Assert.DoesNotContain("401", read.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Malformed_tool_response_has_no_amount()
    {
        FinanceRead read = FinanceReadReply.Compose("not-json");

        Assert.Equal(FinanceReadReply.Unavailable, read.Text);
        Assert.Equal("none", read.Source);
    }

    [Fact]
    public void Placeholder_is_not_shown_to_the_customer()
    {
        string reply = FinanceReadReply.StripPlaceholders("موجودی [price-from-tool] undefined NaN");

        Assert.Equal(FinanceReadReply.Unavailable, reply);
        Assert.DoesNotContain("[price-from-tool]", reply, StringComparison.Ordinal);
    }

    [Fact]
    public void Negative_amount_is_not_presented_as_a_balance()
    {
        FinanceRead read = FinanceReadReply.Compose(
            """
            {
              "success": true,
              "source": "finance.wallet+finance.credit-account",
              "wallet": { "balanceMinorUnits": -50 },
              "credit": { "availableMinorUnits": 10, "limitMinorUnits": 10 }
            }
            """);

        Assert.Contains("نامعتبر", read.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("-50", read.Text, StringComparison.Ordinal);
        Assert.False(read.HasAmounts);
    }

    [Fact]
    public void Final_reply_rejects_an_amount_that_differs_from_the_tool()
    {
        FinanceRead read = FinanceReadReply.Compose(RealFinance);
        const string invented = "موجودی کیف پول 999999 ریال است. اعتبار قابل استفاده 1 ریال است.";

        Assert.True(FinanceReadReply.ShowsOnlyToolAmounts(read.Text, 250000, 400000));
        Assert.False(FinanceReadReply.ShowsOnlyToolAmounts(invented, 250000, 400000));
    }
}
