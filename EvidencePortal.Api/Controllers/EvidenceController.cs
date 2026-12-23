using EvidencePortal.Api.Data;
using EvidencePortal.Api.Dtos;
using EvidencePortal.Api.Models;
using EvidencePortal.Api.Services;
using EvidencePortal.Api.Services.Ai;
using EvidencePortal.Api.Services.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EvidencePortal.Api.Controllers;

[ApiController]
[Route("api/evidence")]
public class EvidenceController(
    AppDbContext db,
    StatusService statuses,
    FileStorage storage,
    CurrentCompany currentCompany,
    IOptions<PortalOptions> options) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<EvidenceDto>> GetAll(
        [FromQuery] int? obligationId,
        [FromQuery] int? evidenceTypeId,
        [FromQuery] EvidenceStatus? status,
        CancellationToken ct)
    {
        var query = db.Evidence.Include(e => e.Obligation).Include(e => e.EvidenceType).Include(e => e.AiAnalysis).AsNoTracking();
        if (obligationId is not null) query = query.Where(e => e.ObligationId == obligationId);
        if (evidenceTypeId is not null) query = query.Where(e => e.EvidenceTypeId == evidenceTypeId);

        var evidence = await query.OrderByDescending(e => e.Date).ThenByDescending(e => e.Id).ToListAsync(ct);
        var result = evidence.Select(e => e.ToDto(statuses));
        if (status is not null) result = result.Where(e => e.Status == status);
        return result.ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<EvidenceDto>> GetById(int id, CancellationToken ct)
    {
        var e = await Load(id, ct);
        return e is null ? NotFound() : e.ToDto(statuses);
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(100 * 1024 * 1024)]
    [ProducesResponseType<EvidenceDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<EvidenceDto>> Create([FromForm] EvidenceCreateForm form, CancellationToken ct)
    {
        var obligation = await db.Obligations.FirstOrDefaultAsync(o => o.Id == form.ObligationId, ct);
        if (obligation is null) ModelState.AddModelError(nameof(form.ObligationId), "Obveza ne postoji.");

        var type = await db.EvidenceTypes.FirstOrDefaultAsync(t => t.Id == form.EvidenceTypeId, ct);
        if (type is null) ModelState.AddModelError(nameof(form.EvidenceTypeId), "Vrsta dokaza ne postoji.");

        if (obligation is null || type is null) return ValidationProblem(ModelState);

        var text = string.IsNullOrWhiteSpace(form.Text) ? null : form.Text.Trim();
        var url = string.IsNullOrWhiteSpace(form.Url) ? null : form.Url.Trim();
        var file = form.File is { Length: > 0 } ? form.File : null;

        ValidateContent(type, file, text, url);

        var date = form.Date ?? statuses.Today;
        if (date > statuses.Today)
            ModelState.AddModelError(nameof(form.Date), "Datum dokaza ne može biti u budućnosti.");

        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var evidence = new Evidence
        {
            CompanyId = currentCompany.RequiredId,
            ObligationId = obligation.Id,
            EvidenceTypeId = type.Id,
            ResponsiblePerson = form.ResponsiblePerson.Trim(),
            Description = string.IsNullOrWhiteSpace(form.Description) ? null : form.Description.Trim(),
            Date = date,
            CreatedUtc = DateTime.UtcNow,
            Text = type.InputMode is InputMode.Text or InputMode.FileOrText ? text : null,
            Url = type.InputMode is InputMode.Url ? url : null,
        };

        if (file is not null && (type.InputMode is InputMode.File or InputMode.FileOrText))
        {
            evidence.FileStoredName = await storage.SaveAsync(file, ct);
            evidence.FileOriginalName = Path.GetFileName(file.FileName);
            evidence.FileContentType = string.IsNullOrEmpty(file.ContentType) ? "application/octet-stream" : file.ContentType;
            evidence.FileSize = file.Length;
        }

        evidence.Name = !string.IsNullOrWhiteSpace(form.Name) ? form.Name.Trim() : DefaultName(type, evidence);

        db.Evidence.Add(evidence);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            storage.Delete(evidence.FileStoredName);
            throw;
        }

        evidence.Obligation = obligation;
        evidence.EvidenceType = type;
        return CreatedAtAction(nameof(GetById), new { id = evidence.Id }, evidence.ToDto(statuses));
    }

    [HttpGet("{id:int}/file")]
    public async Task<IActionResult> Download(int id, [FromQuery] bool inline, CancellationToken ct)
    {
        var e = await db.Evidence.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e?.FileStoredName is null || !storage.Exists(e.FileStoredName)) return NotFound();

        var path = storage.GetPath(e.FileStoredName);
        var contentType = e.FileContentType ?? "application/octet-stream";
        return inline
            ? PhysicalFile(path, contentType, enableRangeProcessing: true)
            : PhysicalFile(path, contentType, e.FileOriginalName ?? e.FileStoredName, enableRangeProcessing: true);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var e = await db.Evidence.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return NotFound();

        db.Evidence.Remove(e);
        await db.SaveChangesAsync(ct);
        storage.Delete(e.FileStoredName);
        return NoContent();
    }

    [HttpPost("{id:int}/analysis")]
    [ProducesResponseType<AiAnalysisDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<AiAnalysisDto>> Analyze(int id, [FromServices] AiAnalysisService ai, CancellationToken ct)
    {
        try
        {
            var analysis = await ai.AnalyzeAsync(id, ct);
            return analysis is null ? NotFound() : analysis.ToDto(analysis.Evidence.Obligation);
        }
        catch (AiNotConfiguredException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = ex.Message });
        }
    }

    [HttpGet("{id:int}/analysis")]
    public async Task<ActionResult<AiAnalysisDto>> GetAnalysis(int id, CancellationToken ct)
    {
        var e = await Load(id, ct);
        if (e?.AiAnalysis is null) return NotFound();
        return e.AiAnalysis.ToDto(e.Obligation);
    }

    private Task<Evidence?> Load(int id, CancellationToken ct) =>
        db.Evidence.Include(e => e.Obligation).Include(e => e.EvidenceType).Include(e => e.AiAnalysis).AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id, ct);

    private void ValidateContent(EvidenceType type, IFormFile? file, string? text, string? url)
    {
        switch (type.InputMode)
        {
            case InputMode.File:
                if (file is null)
                    ModelState.AddModelError("File", $"Za vrstu \"{type.Name}\" potrebno je priložiti datoteku.");
                break;

            case InputMode.Text:
                if (text is null)
                    ModelState.AddModelError("Text", $"Za vrstu \"{type.Name}\" potrebno je unijeti tekst.");
                break;

            case InputMode.Url:
                if (url is null)
                    ModelState.AddModelError("Url", "Potrebno je unijeti poveznicu.");
                else if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                    ModelState.AddModelError("Url", "Poveznica mora biti ispravan http(s) URL.");
                break;

            case InputMode.FileOrText:
                if (file is null && text is null)
                    ModelState.AddModelError("File", $"Za vrstu \"{type.Name}\" priložite datoteku ili unesite tekst.");
                break;
        }

        if (file is null) return;

        var max = options.Value.MaxFileSizeMb * 1024L * 1024L;
        if (file.Length > max)
            ModelState.AddModelError("File", $"Datoteka je veća od {options.Value.MaxFileSizeMb} MB.");

        var allowed = type.AllowedExtensions.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (allowed.Length > 0 && !allowed.Contains(ext))
            ModelState.AddModelError("File", $"Nedozvoljena vrsta datoteke ({ext}). Dozvoljeno: {string.Join(", ", allowed)}");
    }

    private static string DefaultName(EvidenceType type, Evidence e)
    {
        if (e.FileOriginalName is not null) return e.FileOriginalName;
        if (e.Url is not null && Uri.TryCreate(e.Url, UriKind.Absolute, out var uri)) return uri.Host + uri.AbsolutePath.TrimEnd('/');
        return $"{type.Name} {e.Date:dd.MM.yyyy.}";
    }
}
