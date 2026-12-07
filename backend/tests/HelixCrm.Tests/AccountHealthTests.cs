using HelixCrm.Api.Features.Shared;

namespace HelixCrm.Tests;

public class AccountHealthTests
{
    [Fact]
    public void Perfect_freshness_with_no_risk_is_healthy_and_has_no_reasons()
    {
        var result = AccountHealth.Compute(100, 0, 0);

        Assert.Equal(AccountHealth.Healthy, result.Label);
        Assert.Equal(100, result.Score);
        Assert.Empty(result.Reasons);
    }

    [Fact]
    public void Freshness_at_the_stale_threshold_is_not_penalised()
    {
        var result = AccountHealth.Compute(50, 0, 0);

        Assert.Equal(50, result.Score);
        Assert.Equal(AccountHealth.Watch, result.Label);
        Assert.DoesNotContain(AccountHealth.StaleReason, result.Reasons);
        Assert.Equal([AccountHealth.FreshnessReason], result.Reasons);
    }

    [Fact]
    public void Freshness_alone_below_healthy_always_has_a_reason()
    {
        var result = AccountHealth.Compute(69, 0, 0);

        Assert.Equal(69, result.Score);
        Assert.Equal(AccountHealth.Watch, result.Label);
        Assert.Equal([AccountHealth.FreshnessReason], result.Reasons);
    }

    [Fact]
    public void Freshness_below_the_stale_threshold_adds_the_stale_reason()
    {
        var result = AccountHealth.Compute(49, 0, 0);

        Assert.Equal(29, result.Score);
        Assert.Equal(AccountHealth.AtRisk, result.Label);
        Assert.Equal([AccountHealth.StaleReason], result.Reasons);
    }

    [Fact]
    public void One_urgent_ticket_costs_fifteen_points_and_caps_the_label()
    {
        var result = AccountHealth.Compute(100, 1, 0);

        Assert.Equal(85, result.Score);
        Assert.Equal(AccountHealth.Watch, result.Label);
        Assert.Equal([AccountHealth.UrgentTicketsReason], result.Reasons);
    }

    [Fact]
    public void Urgent_ticket_penalty_is_capped()
    {
        var result = AccountHealth.Compute(100, 10, 0);

        Assert.Equal(70, result.Score);
        Assert.Equal(AccountHealth.Watch, result.Label);
        Assert.Equal([AccountHealth.UrgentTicketsReason], result.Reasons);
    }

    [Fact]
    public void Overdue_invoices_cost_ten_points_each_and_are_capped()
    {
        var two = AccountHealth.Compute(100, 0, 2);
        Assert.Equal(80, two.Score);
        Assert.Equal(AccountHealth.Watch, two.Label);
        Assert.Equal([AccountHealth.OverdueInvoicesReason], two.Reasons);

        var many = AccountHealth.Compute(100, 0, 10);
        Assert.Equal(70, many.Score);
    }

    [Fact]
    public void Score_never_drops_below_zero()
    {
        var result = AccountHealth.Compute(0, 9, 9);

        Assert.Equal(0, result.Score);
        Assert.Equal(AccountHealth.AtRisk, result.Label);
        Assert.Equal(
            [AccountHealth.StaleReason, AccountHealth.UrgentTicketsReason, AccountHealth.OverdueInvoicesReason],
            result.Reasons);
    }

    [Theory]
    [InlineData(70, 2, 0, 40, "Watch")]   // 70 - 30 = 40, the Watch floor
    [InlineData(69, 2, 0, 39, "At risk")] // one point below the Watch floor
    [InlineData(100, 2, 0, 70, "Watch")]  // score is healthy but a risk reason caps the label
    public void Label_boundaries_are_deterministic(int freshness, int urgent, int overdue, int expectedScore, string expectedLabel)
    {
        var result = AccountHealth.Compute(freshness, urgent, overdue);

        Assert.Equal(expectedScore, result.Score);
        Assert.Equal(expectedLabel, result.Label);
    }

    [Fact]
    public void Watch_label_always_has_at_least_one_reason()
    {
        var result = AccountHealth.Compute(60, 0, 0);

        Assert.Equal(AccountHealth.Watch, result.Label);
        Assert.NotEmpty(result.Reasons);
    }

    [Fact]
    public void At_risk_wins_when_the_score_is_below_forty_even_with_reasons()
    {
        var result = AccountHealth.Compute(60, 2, 2);

        Assert.True(result.Score < 40);
        Assert.Equal(AccountHealth.AtRisk, result.Label);
        Assert.NotEmpty(result.Reasons);
    }

    [Fact]
    public void Negative_inputs_are_treated_as_zero()
    {
        var result = AccountHealth.Compute(100, -5, -5);

        Assert.Equal(100, result.Score);
        Assert.Equal(AccountHealth.Healthy, result.Label);
        Assert.Empty(result.Reasons);
    }

    [Fact]
    public void Freshness_above_hundred_is_clamped()
    {
        var result = AccountHealth.Compute(150, 0, 0);

        Assert.Equal(100, result.Score);
    }
}
