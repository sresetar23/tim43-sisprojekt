using EvidencePortal.Api.Dtos;
using EvidencePortal.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace EvidencePortal.Api.Controllers;

[ApiController]
[Route("api/export")]
public class ExportController(ExportService export) : ControllerBase
{
    [HttpPost]
    [Produces("application/zip")]
    public async Task<IActionResult> Generate([FromBody] ExportRequest request, CancellationToken ct)
    {
        var zip = await export.BuildZipAsync(request.ObligationIds.Distinct().ToList(), ct);
        if (zip is null) return NotFound(new { message = "Nijedna od odabranih obveza ne postoji." });
        return File(zip, "application/zip", $"revizija_{DateTime.Now:yyyyMMdd_HHmm}.zip");
    }

    [HttpGet]
    [Produces("application/zip")]
    public Task<IActionResult> GenerateGet([FromQuery] int[] obligationIds, CancellationToken ct) =>
        obligationIds.Length == 0
            ? Task.FromResult<IActionResult>(BadRequest(new { message = "Odaberite barem jednu obvezu." }))
            : Generate(new ExportRequest(obligationIds), ct);
}
