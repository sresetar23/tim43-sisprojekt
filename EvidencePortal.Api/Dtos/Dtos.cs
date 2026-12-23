using System.ComponentModel.DataAnnotations;
using EvidencePortal.Api.Models;

namespace EvidencePortal.Api.Dtos;

public record CompanyDto(int Id, string Name, string Oib);

public record RegisterRequest(
    [Required(ErrorMessage = "Naziv tvrtke je obavezan.")]
    [MaxLength(200, ErrorMessage = "Naziv tvrtke može imati najviše 200 znakova.")]
    string CompanyName,

    [Required(ErrorMessage = "OIB je obavezan.")]
    string Oib,

    [Required(ErrorMessage = "Lozinka je obavezna.")]
    [MinLength(8, ErrorMessage = "Lozinka mora imati barem 8 znakova.")]
    [MaxLength(128, ErrorMessage = "Lozinka može imati najviše 128 znakova.")]
    string Password);

public record LoginRequest(
    [Required(ErrorMessage = "OIB je obavezan.")] string Oib,
    [Required(ErrorMessage = "Lozinka je obavezna.")] string Password);

public record CategoryDto(int Id, string Code, string Name, int ObligationCount);

public record ObligationSummaryDto(
    int Id,
    string Code,
    string Name,
    int CategoryId,
    string Category,
    int ReviewIntervalMonths,
    int EvidenceCount,
    EvidenceStatus Status,
    DateOnly? ValidUntil);

public record ObligationDetailsDto(
    int Id,
    string Code,
    string Name,
    string Description,
    string Source,
    int CategoryId,
    string Category,
    int ReviewIntervalMonths,
    EvidenceStatus Status,
    DateOnly? ValidUntil,
    IReadOnlyList<string> EvidenceSuggestions,
    IReadOnlyList<EvidenceDto> Evidence);

public record EvidenceTypeDto(
    int Id,
    string Code,
    string Name,
    InputMode InputMode,
    IReadOnlyList<string> AllowedExtensions);

public record EvidenceDto(
    int Id,
    int ObligationId,
    string ObligationCode,
    string ObligationName,
    int EvidenceTypeId,
    string EvidenceTypeCode,
    string EvidenceType,
    string Name,
    string? Description,
    string ResponsiblePerson,
    DateOnly Date,
    DateOnly ValidUntil,
    EvidenceStatus Status,
    string? Text,
    string? Url,
    string? FileName,
    long? FileSize,
    string? FileUrl,
    DateTime CreatedUtc,
    AiAnalysisDto? AiAnalysis);

public class EvidenceCreateForm
{
    [Required(ErrorMessage = "Odaberite obvezu.")] public int ObligationId { get; set; }
    [Required(ErrorMessage = "Odaberite vrstu dokaza.")] public int EvidenceTypeId { get; set; }

    [MaxLength(300)] public string? Name { get; set; }

    [Required(ErrorMessage = "Odgovorna osoba je obavezna."), MaxLength(200)]
    public string ResponsiblePerson { get; set; } = "";

    public DateOnly? Date { get; set; }

    [MaxLength(2000)] public string? Description { get; set; }

    public string? Text { get; set; }

    [MaxLength(2000)] public string? Url { get; set; }

    public IFormFile? File { get; set; }
}

public record AiRelevantDto(int ObligationId, string Code, string Name, Coverage Coverage, string Reasoning);

public record AiAnalysisDto(
    int EvidenceId,
    AiStatus Status,
    AiVerdict? Verdict,
    string? Model,
    int SelectedObligationId,
    string SelectedObligationCode,
    string SelectedObligationName,
    Coverage? SelectedCoverage,
    string? SelectedReasoning,
    int? SuggestedObligationId,
    string? SuggestedObligationCode,
    string? SuggestedObligationName,
    Coverage? SuggestedCoverage,
    bool Matches,
    int? Confidence,
    string? Reasoning,
    bool ContentRead,
    string? ContentNote,
    IReadOnlyList<AiRelevantDto> Relevant,
    string? Error,
    DateTime CreatedUtc);

public record AiStatusDto(bool Enabled, string? Model);

public record CategoryCoverageDto(
    int Id,
    string Code,
    string Name,
    int ObligationCount,
    int Covered,
    double CoveragePercent,
    EvidenceStatus Status,
    int Valid,
    int ExpiringSoon,
    int Expired,
    int Missing);

public record DashboardDto(
    int TotalObligations,
    int CoveredObligations,
    double CoveragePercent,
    int Valid,
    int ExpiringSoon,
    int Expired,
    int Missing,
    int ExpiredOrMissing,
    int ExpiringSoonDays,
    IReadOnlyList<CategoryCoverageDto> Categories);

public record ExportRequest(
    [Required(ErrorMessage = "Odaberite barem jednu obvezu.")]
    [MinLength(1, ErrorMessage = "Odaberite barem jednu obvezu.")]
    IReadOnlyList<int> ObligationIds);
