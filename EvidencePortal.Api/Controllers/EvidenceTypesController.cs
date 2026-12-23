using EvidencePortal.Api.Data;
using EvidencePortal.Api.Dtos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EvidencePortal.Api.Controllers;

[ApiController]
[Route("api/evidence-types")]
public class EvidenceTypesController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<EvidenceTypeDto>> GetAll(CancellationToken ct)
    {
        var types = await db.EvidenceTypes.OrderBy(t => t.SortOrder).ToListAsync(ct);
        return types.Select(t => t.ToDto()).ToList();
    }
}
