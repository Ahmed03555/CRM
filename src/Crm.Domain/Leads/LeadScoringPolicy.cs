using Crm.Domain.Common;

namespace Crm.Domain.Leads;

/// <summary>
/// Rule-based lead scoring (0..100). Kept as a pure domain policy so it is
/// trivially unit-testable and can later be swapped for an ML model.
/// </summary>
public static class LeadScoringPolicy
{
    private static readonly string[] SeniorTitles = ["ceo", "cto", "cfo", "founder", "owner", "director", "vp", "head", "manager"];

    public static int Calculate(Lead lead)
    {
        var score = 0;

        if (!string.IsNullOrWhiteSpace(lead.Email)) score += 15;
        if (!string.IsNullOrWhiteSpace(lead.Phone)) score += 10;
        if (!string.IsNullOrWhiteSpace(lead.CompanyName)) score += 15;

        if (lead.JobTitle is { Length: > 0 } title &&
            SeniorTitles.Any(t => title.Contains(t, StringComparison.OrdinalIgnoreCase)))
        {
            score += 25;
        }

        score += lead.Source switch
        {
            LeadSource.Referral => 25,
            LeadSource.Partner => 20,
            LeadSource.Event => 15,
            LeadSource.Website => 10,
            LeadSource.Email or LeadSource.SocialMedia or LeadSource.Advertisement => 5,
            _ => 0
        };

        score += lead.Status switch
        {
            LeadStatus.Qualified => 10,
            LeadStatus.Contacted => 5,
            _ => 0
        };

        return Math.Clamp(score, 0, 100);
    }
}
