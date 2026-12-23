using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using EvidencePortal.Api.Data;
using EvidencePortal.Api.Models;
using EvidencePortal.Api.Services.Auth;
using Microsoft.EntityFrameworkCore;

namespace EvidencePortal.Api.Services;

public class ExportService(AppDbContext db, StatusService statuses, FileStorage storage, CurrentCompany currentCompany)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        Converters = { new JsonStringEnumConverter() },
    };

    public async Task<byte[]?> BuildZipAsync(IReadOnlyCollection<int> obligationIds, CancellationToken ct)
    {
        var company = await db.Companies.AsNoTracking().FirstAsync(c => c.Id == currentCompany.RequiredId, ct);

        var obligations = await db.Obligations
            .Where(o => obligationIds.Contains(o.Id))
            .Include(o => o.Category)
            .Include(o => o.Evidence).ThenInclude(e => e.EvidenceType)
            .AsNoTracking()
            .AsSplitQuery()
            .ToListAsync(ct);

        if (obligations.Count == 0) return null;
        obligations = obligations.OrderBy(o => o.Category.SortOrder).ThenBy(o => o.Code).ToList();

        var generated = DateTime.Now;
        using var ms = new MemoryStream();
        var manifestObligations = new List<ManifestObligation>();

        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var o in obligations)
            {
                var (status, validUntil) = statuses.ObligationState(o);
                var manifestEvidence = new List<ManifestEvidence>();

                foreach (var e in o.Evidence.OrderByDescending(e => e.Date).ThenBy(e => e.Id))
                {
                    var pathInZip = await AddContentAsync(zip, o, e, ct);
                    var eValidUntil = StatusService.ValidUntil(e, o.ReviewIntervalMonths);
                    manifestEvidence.Add(new ManifestEvidence(
                        e.Id, e.EvidenceType.Code, e.EvidenceType.Name, e.Name, e.Description,
                        e.Date, eValidUntil, statuses.StatusForDate(eValidUntil), e.ResponsiblePerson,
                        pathInZip, e.FileOriginalName, e.Url, e.Text));
                }

                manifestObligations.Add(new ManifestObligation(
                    o.Id, o.Code, o.Name, o.Category.Name, o.Source, o.ReviewIntervalMonths,
                    status, validUntil, manifestEvidence));
            }

            var manifest = new Manifest(
                generated, new ManifestCompany(company.Name, company.Oib),
                manifestObligations.Count, manifestObligations.Sum(x => x.Evidence.Count), manifestObligations);
            await WriteTextAsync(zip, "manifest.json", JsonSerializer.Serialize(manifest, JsonOptions), ct);
            await WriteTextAsync(zip, "index.html", IndexHtml(manifest), ct);
        }

        return ms.ToArray();
    }

    private async Task<string?> AddContentAsync(ZipArchive zip, Obligation o, Evidence e, CancellationToken ct)
    {
        var folder = $"evidence/{SafeName(o.Code)}";

        if (e.FileStoredName is not null && storage.Exists(e.FileStoredName))
        {
            var name = $"{folder}/{e.Id}_{SafeName(e.FileOriginalName ?? e.FileStoredName)}";
            var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
            await using var input = File.OpenRead(storage.GetPath(e.FileStoredName));
            await using var output = await entry.OpenAsync(ct);
            await input.CopyToAsync(output, ct);
            return name;
        }

        if (e.Text is not null)
        {
            var name = $"{folder}/{e.Id}_{SafeName(Path.GetFileNameWithoutExtension(e.Name))}.txt";
            var sb = new StringBuilder()
                .AppendLine($"Obveza: {o.Code} – {o.Name}")
                .AppendLine($"Vrsta dokaza: {e.EvidenceType.Name}")
                .AppendLine($"Odgovorna osoba: {e.ResponsiblePerson}")
                .AppendLine($"Datum: {e.Date:dd.MM.yyyy.}");
            if (e.Description is not null) sb.AppendLine($"Opis: {e.Description}");
            sb.AppendLine().AppendLine(e.Text);
            await WriteTextAsync(zip, name, sb.ToString(), ct);
            return name;
        }

        return null;
    }

    private static async Task WriteTextAsync(ZipArchive zip, string name, string content, CancellationToken ct)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        await using var s = await entry.OpenAsync(ct);
        await using var w = new StreamWriter(s, new UTF8Encoding(false));
        await w.WriteAsync(content.AsMemory(), ct);
    }

    private static string SafeName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(name.Length);
        foreach (var c in name) sb.Append(invalid.Contains(c) || c == '/' || c == '\\' ? '_' : c);
        var r = sb.ToString().Trim().TrimStart('.');
        return r.Length == 0 ? "file" : r.Length > 120 ? r[..120] : r;
    }

    private static string StatusLabel(EvidenceStatus s) => s switch
    {
        EvidenceStatus.Valid => "Valjano",
        EvidenceStatus.ExpiringSoon => "Uskoro ističe",
        EvidenceStatus.Expired => "Isteklo",
        _ => "Nedostaje",
    };

    private static string StatusClass(EvidenceStatus s) => s switch
    {
        EvidenceStatus.Valid => "ok",
        EvidenceStatus.ExpiringSoon => "warn",
        _ => "bad",
    };

    private static string IndexHtml(Manifest m)
    {
        static string E(string? s) => WebUtility.HtmlEncode(s ?? "");
        static string Badge(EvidenceStatus s) => $"<span class=\"badge {StatusClass(s)}\">{StatusLabel(s)}</span>";

        var sb = new StringBuilder();
        sb.Append("""
            <!DOCTYPE html>
            <html lang="hr">
            <head>
            <meta charset="utf-8">
            <title>Paket za reviziju</title>
            <style>
              body{font-family:system-ui,Segoe UI,Arial,sans-serif;margin:2rem;color:#1f2937;background:#f6f7f9}
              h1{margin:0 0 .25rem} .muted{color:#6b7280}
              section{background:#fff;border:1px solid #e5e7eb;border-radius:8px;padding:1rem 1.25rem;margin:1rem 0}
              table{width:100%;border-collapse:collapse;margin-top:.5rem} th,td{text-align:left;padding:.5rem;border-top:1px solid #e5e7eb;vertical-align:top}
              th{background:#eef1f5;font-size:.9rem;color:#4b5563}
              .badge{display:inline-block;padding:.15rem .6rem;border-radius:999px;font-weight:600;font-size:.85rem}
              .ok{background:#e3f4ea;color:#166534}.warn{background:#fdf1d8;color:#854d0e}.bad{background:#fde2e2;color:#991b1b}
              pre{white-space:pre-wrap;margin:0;font-size:.85rem}
            </style>
            </head>
            <body>
            """);
        sb.Append($"<h1>Paket za reviziju</h1><p class=\"muted\">{E(m.Company.Name)} (OIB {E(m.Company.Oib)}) · Generirano: {m.Generated:dd.MM.yyyy. HH:mm} · Obveza: {m.ObligationCount} · Dokaza: {m.EvidenceCount}</p>");

        sb.Append("<section><h2>Pregled</h2><table><tr><th>ID</th><th>Obveza</th><th>Kategorija</th><th>Dokaza</th><th>Vrijedi do</th><th>Status</th></tr>");
        foreach (var o in m.Obligations)
            sb.Append($"<tr><td><a href=\"#{E(o.Code)}\">{E(o.Code)}</a></td><td>{E(o.Name)}</td><td>{E(o.Category)}</td><td>{o.Evidence.Count}</td><td>{o.ValidUntil:dd.MM.yyyy.}</td><td>{Badge(o.Status)}</td></tr>");
        sb.Append("</table></section>");

        foreach (var o in m.Obligations)
        {
            sb.Append($"<section id=\"{E(o.Code)}\"><h2>{E(o.Code)} · {E(o.Name)}</h2>");
            sb.Append($"<p class=\"muted\">{E(o.Category)} · Izvor: {E(o.Source)} · Interval pregleda: {o.ReviewIntervalMonths} mj. · {Badge(o.Status)}</p>");

            if (o.Evidence.Count == 0)
            {
                sb.Append("<p><em>Nema priloženih dokaza.</em></p></section>");
                continue;
            }

            sb.Append("<table><tr><th>Naziv</th><th>Vrsta</th><th>Datum</th><th>Vrijedi do</th><th>Odgovorna osoba</th><th>Status</th><th>Sadržaj</th></tr>");
            foreach (var e in o.Evidence)
            {
                string content;
                if (e.Url is not null) content = $"<a href=\"{E(e.Url)}\">{E(e.Url)}</a>";
                else if (e.File is not null) content = $"<a href=\"{E(e.File)}\">{E(e.File)}</a>";
                else content = "";
                if (e.Text is not null && e.File is null) content += $"<pre>{E(e.Text)}</pre>";
                if (e.Description is not null) content += $"<div class=\"muted\">{E(e.Description)}</div>";

                sb.Append($"<tr><td>{E(e.Name)}</td><td>{E(e.Type)}</td><td>{e.Date:dd.MM.yyyy.}</td><td>{e.ValidUntil:dd.MM.yyyy.}</td><td>{E(e.Owner)}</td><td>{Badge(e.Status)}</td><td>{content}</td></tr>");
            }
            sb.Append("</table></section>");
        }

        sb.Append("</body></html>");
        return sb.ToString();
    }

    private sealed record Manifest(
        DateTime Generated, ManifestCompany Company, int ObligationCount, int EvidenceCount,
        List<ManifestObligation> Obligations);

    private sealed record ManifestCompany(string Name, string Oib);

    private sealed record ManifestObligation(
        int ObligationId, string Code, string Name, string Category, string Source, int ReviewIntervalMonths,
        EvidenceStatus Status, DateOnly? ValidUntil, List<ManifestEvidence> Evidence);

    private sealed record ManifestEvidence(
        int EvidenceId, string TypeCode, string Type, string Name, string? Description,
        DateOnly Date, DateOnly ValidUntil, EvidenceStatus Status, string Owner,
        string? File, string? OriginalFileName, string? Url, string? Text);
}
