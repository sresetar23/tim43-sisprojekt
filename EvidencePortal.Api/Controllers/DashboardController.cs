using EvidencePortal.Api.Data;
using EvidencePortal.Api.Dtos;
using EvidencePortal.Api.Models;
using EvidencePortal.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EvidencePortal.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
public class DashboardController(AppDbContext db, StatusService statuses) : ControllerBase
{
    [HttpGet]
    public async Task<DashboardDto> Get(CancellationToken ct)
    {
        var categories = await db.Categories
            .Include(k => k.Obligations).ThenInclude(o => o.Evidence)
            .AsNoTracking()
            .AsSplitQuery()
            .OrderBy(k => k.SortOrder)
            .ToListAsync(ct);

        var byCategory = categories
            .Where(k => k.Obligations.Count > 0)
            .Select(k =>
            {
                var s = k.Obligations.Select(o => statuses.ObligationState(o).Status).ToList();
                var covered = s.Count(StatusService.IsCovered);
                return new CategoryCoverageDto(
                    k.Id, k.Code, k.Name,
                    ObligationCount: s.Count,
                    Covered: covered,
                    CoveragePercent: Percent(covered, s.Count),
                    Status: s.Max(),
                    Valid: s.Count(x => x == EvidenceStatus.Valid),
                    ExpiringSoon: s.Count(x => x == EvidenceStatus.ExpiringSoon),
                    Expired: s.Count(x => x == EvidenceStatus.Expired),
                    Missing: s.Count(x => x == EvidenceStatus.Missing));
            })
            .ToList();

        var total = byCategory.Sum(k => k.ObligationCount);
        var valid = byCategory.Sum(k => k.Valid);
        var expiringSoon = byCategory.Sum(k => k.ExpiringSoon);
        var expired = byCategory.Sum(k => k.Expired);
        var missing = byCategory.Sum(k => k.Missing);

        return new DashboardDto(
            TotalObligations: total,
            CoveredObligations: valid + expiringSoon,
            CoveragePercent: Percent(valid + expiringSoon, total),
            Valid: valid,
            ExpiringSoon: expiringSoon,
            Expired: expired,
            Missing: missing,
            ExpiredOrMissing: expired + missing,
            ExpiringSoonDays: statuses.ExpiringSoonDays,
            Categories: byCategory);
    }

    private static double Percent(int part, int total) =>
        total == 0 ? 0 : Math.Round(100.0 * part / total, 1);
}
