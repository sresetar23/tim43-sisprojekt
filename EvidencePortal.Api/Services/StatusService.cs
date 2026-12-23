using EvidencePortal.Api.Models;
using Microsoft.Extensions.Options;

namespace EvidencePortal.Api.Services;

public class StatusService(IOptions<PortalOptions> options, TimeProvider time)
{
    public int ExpiringSoonDays => options.Value.ExpiringSoonDays;

    public DateOnly Today => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    public static DateOnly ValidUntil(Evidence e, int intervalMonths) => e.Date.AddMonths(intervalMonths);

    public EvidenceStatus StatusForDate(DateOnly validUntil)
    {
        var today = Today;
        if (validUntil < today) return EvidenceStatus.Expired;
        if (validUntil <= today.AddDays(ExpiringSoonDays)) return EvidenceStatus.ExpiringSoon;
        return EvidenceStatus.Valid;
    }

    public EvidenceStatus StatusForEvidence(Evidence e, int intervalMonths) => StatusForDate(ValidUntil(e, intervalMonths));

    public (EvidenceStatus Status, DateOnly? ValidUntil) ObligationState(Obligation o)
    {
        if (o.Evidence.Count == 0) return (EvidenceStatus.Missing, null);
        var latest = o.Evidence.Max(e => ValidUntil(e, o.ReviewIntervalMonths));
        return (StatusForDate(latest), latest);
    }

    public static bool IsCovered(EvidenceStatus s) => s is EvidenceStatus.Valid or EvidenceStatus.ExpiringSoon;
}
