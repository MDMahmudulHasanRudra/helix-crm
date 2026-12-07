namespace HelixCrm.Api.Features.Shared;

/// <summary>
/// Deterministic relationship-health score for an account. The same inputs always
/// produce the same label, score and reasons so the account list and the workspace
/// never disagree.
/// </summary>
public static class AccountHealth
{
    public const string Healthy = "Healthy";
    public const string Watch = "Watch";
    public const string AtRisk = "At risk";

    public const string StaleReason = "Data is stale";
    public const string FreshnessReason = "Data needs refreshing";
    public const string UrgentTicketsReason = "Urgent tickets open";
    public const string OverdueInvoicesReason = "Overdue invoices";

    // Freshness below this is treated as stale data and penalised.
    private const int StaleFreshness = 50;
    private const int StalePenalty = 20;

    private const int UrgentTicketPenalty = 15;
    private const int UrgentTicketPenaltyCap = 30;
    private const int OverdueInvoicePenalty = 10;
    private const int OverdueInvoicePenaltyCap = 30;

    private const int HealthyFloor = 70;
    private const int WatchFloor = 40;

    public static AccountHealthResult Compute(int dataFreshnessScore, int urgentOpenTickets, int overdueInvoices)
    {
        var freshness = Math.Clamp(dataFreshnessScore, 0, 100);
        var score = freshness;
        var reasons = new List<string>(3);

        if (freshness < StaleFreshness)
        {
            score -= StalePenalty;
            reasons.Add(StaleReason);
        }

        var urgent = Math.Max(0, urgentOpenTickets);
        if (urgent > 0)
        {
            score -= Math.Min(UrgentTicketPenaltyCap, urgent * UrgentTicketPenalty);
            reasons.Add(UrgentTicketsReason);
        }

        var overdue = Math.Max(0, overdueInvoices);
        if (overdue > 0)
        {
            score -= Math.Min(OverdueInvoicePenaltyCap, overdue * OverdueInvoicePenalty);
            reasons.Add(OverdueInvoicesReason);
        }

        score = Math.Clamp(score, 0, 100);

        // A label below Healthy must always explain itself. When only freshness is
        // pulling the score down, say so.
        if (reasons.Count == 0 && freshness < HealthyFloor)
            reasons.Add(FreshnessReason);

        // Any risk reason caps the label at Watch even if the score still looks good.
        var label = score < WatchFloor
            ? AtRisk
            : score < HealthyFloor || reasons.Count > 0
                ? Watch
                : Healthy;

        return new AccountHealthResult(label, score, reasons.ToArray());
    }
}

public sealed record AccountHealthResult(string Label, int Score, string[] Reasons);
