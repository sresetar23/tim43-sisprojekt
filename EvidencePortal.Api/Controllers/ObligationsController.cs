using EvidencePortal.Api.Data;
using EvidencePortal.Api.Dtos;
using EvidencePortal.Api.Models;
using EvidencePortal.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EvidencePortal.Api.Controllers;

[ApiController]
[Route("api/obligations")]
public class ObligationsController(AppDbContext db, StatusService statuses) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<ObligationSummaryDto>> GetAll(
        [FromQuery] int? categoryId,
        [FromQuery] EvidenceStatus? status,
        CancellationToken ct)
    {
        var query = db.Obligations.Include(o => o.Category).Include(o => o.Evidence).AsNoTracking();
        if (categoryId is not null) query = query.Where(o => o.CategoryId == categoryId);

        var obligations = await query.ToListAsync(ct);
        var result = obligations
            .OrderBy(o => o.Category.SortOrder).ThenBy(o => o.Code)
            .Select(o => o.ToSummary(statuses));

        if (status is not null) result = result.Where(o => o.Status == status);
        return result.ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ObligationDetailsDto>> GetById(int id, CancellationToken ct)
    {
        var o = await db.Obligations
            .Include(x => x.Category)
            .Include(x => x.EvidenceSuggestions)
            .Include(x => x.Evidence).ThenInclude(e => e.EvidenceType)
            .Include(x => x.Evidence).ThenInclude(e => e.AiAnalysis)
            .AsNoTracking()
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (o is null) return NotFound();

        foreach (var e in o.Evidence) e.Obligation = o;

        var (status, validUntil) = statuses.ObligationState(o);
        return new ObligationDetailsDto(
            o.Id, o.Code, o.Name, o.Description, o.Source, o.CategoryId, o.Category.Name,
            o.ReviewIntervalMonths, status, validUntil,
            o.EvidenceSuggestions.OrderBy(p => p.SortOrder).Select(p => p.Text).ToList(),
            o.Evidence.OrderByDescending(e => e.Date).ThenByDescending(e => e.Id).Select(e => e.ToDto(statuses)).ToList());
    }

    [HttpGet("{id:int}/suggestions")]
    public async Task<ActionResult<IReadOnlyList<string>>> GetSuggestions(int id, CancellationToken ct)
    {
        if (!await db.Obligations.AnyAsync(o => o.Id == id, ct)) return NotFound();
        return await db.EvidenceSuggestions
            .Where(p => p.ObligationId == id)
            .OrderBy(p => p.SortOrder)
            .Select(p => p.Text)
            .ToListAsync(ct);
    }
}
