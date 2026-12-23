using EvidencePortal.Api.Data;
using EvidencePortal.Api.Dtos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EvidencePortal.Api.Controllers;

[ApiController]
[Route("api/categories")]
public class CategoriesController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<CategoryDto>> GetAll(CancellationToken ct) =>
        await db.Categories
            .OrderBy(k => k.SortOrder)
            .Select(k => new CategoryDto(k.Id, k.Code, k.Name, k.Obligations.Count))
            .ToListAsync(ct);
}
