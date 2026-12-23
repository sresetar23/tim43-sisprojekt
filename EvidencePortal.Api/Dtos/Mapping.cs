using System.Text.Json;
using EvidencePortal.Api.Models;
using EvidencePortal.Api.Services;
using EvidencePortal.Api.Services.Ai;

namespace EvidencePortal.Api.Dtos;

public static class Mapping
{
    public static CompanyDto ToDto(this Company c) => new(c.Id, c.Name, c.Oib);

    public static EvidenceDto ToDto(this Evidence e, StatusService s)
    {
        var validUntil = StatusService.ValidUntil(e, e.Obligation.ReviewIntervalMonths);
        return new EvidenceDto(
            e.Id, e.ObligationId, e.Obligation.Code, e.Obligation.Name,
            e.EvidenceTypeId, e.EvidenceType.Code, e.EvidenceType.Name,
            e.Name, e.Description, e.ResponsiblePerson,
            e.Date, validUntil, s.StatusForDate(validUntil),
            e.Text, e.Url,
            e.FileOriginalName, e.FileSize,
            e.FileStoredName is null ? null : $"/api/evidence/{e.Id}/file",
            e.CreatedUtc,
            e.AiAnalysis?.ToDto(e.Obligation));
    }

    public static AiAnalysisDto ToDto(this AiAnalysis a, Obligation selected)
    {
        List<AiRelevantRecord> relevant;
        try
        {
            relevant = JsonSerializer.Deserialize<List<AiRelevantRecord>>(a.RelevantJson, AiAnalysisService.JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            relevant = [];
        }

        return new AiAnalysisDto(
            a.EvidenceId, a.Status, AiAnalysisService.Verdict(a), a.Model,
            selected.Id, selected.Code, selected.Name,
            a.SelectedCoverage, a.SelectedReasoning,
            a.SuggestedObligationId, a.SuggestedObligationCode, a.SuggestedObligationName, a.SuggestedCoverage,
            a.Status == AiStatus.Success && a.SuggestedObligationId == selected.Id,
            a.Confidence, a.Reasoning, a.ContentRead, a.ContentNote,
            relevant.Select(r => new AiRelevantDto(r.ObligationId, r.Code, r.Name, r.Coverage, r.Reasoning)).ToList(),
            a.Error, a.CreatedUtc);
    }

    public static ObligationSummaryDto ToSummary(this Obligation o, StatusService s)
    {
        var (status, validUntil) = s.ObligationState(o);
        return new ObligationSummaryDto(o.Id, o.Code, o.Name, o.CategoryId, o.Category.Name,
            o.ReviewIntervalMonths, o.Evidence.Count, status, validUntil);
    }

    public static EvidenceTypeDto ToDto(this EvidenceType t) => new(
        t.Id, t.Code, t.Name, t.InputMode,
        t.AllowedExtensions.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}
