using System.Text.Json;
using System.Text.Json.Serialization;
using EvidencePortal.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EvidencePortal.Api.Data;

public static class DbSeeder
{
    private static readonly (string Name, string Code)[] KnownCategories =
    [
        ("Upravljanje i rukovođenje", "GOV"),
        ("Upravljanje rizicima", "RSK"),
        ("Tehničke i organizacijske mjere", "TOM"),
        ("Postupanje u slučaju incidenta", "INC"),
        ("Kontinuitet poslovanja", "BCP"),
        ("Osvještavanje i osposobljavanje", "TRN"),
        ("Nadzor nad dobavljačima", "SUP"),
    ];

    private static readonly EvidenceType[] EvidenceTypes =
    [
        new() { Id = 1, Code = "DOCUMENT", Name = "Dokument", InputMode = InputMode.File, SortOrder = 1,
                AllowedExtensions = ".pdf,.doc,.docx,.xls,.xlsx,.odt,.ods,.ppt,.pptx,.txt,.csv,.log,.zip" },
        new() { Id = 2, Code = "SCREENSHOT", Name = "Snimka zaslona", InputMode = InputMode.File, SortOrder = 2,
                AllowedExtensions = ".png,.jpg,.jpeg,.gif,.webp,.bmp,.pdf" },
        new() { Id = 3, Code = "CONFIGURATION", Name = "Konfiguracija", InputMode = InputMode.FileOrText, SortOrder = 3,
                AllowedExtensions = ".txt,.conf,.cfg,.config,.json,.yaml,.yml,.xml,.ini,.log,.rules" },
        new() { Id = 4, Code = "LINK", Name = "Poveznica", InputMode = InputMode.Url, SortOrder = 4 },
        new() { Id = 5, Code = "ATTESTATION_NOTE", Name = "Atestacijska bilješka", InputMode = InputMode.Text, SortOrder = 5 },
    ];

    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var options = services.GetRequiredService<IOptions<PortalOptions>>().Value;
        var log = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DbSeeder));

        await db.Database.EnsureCreatedAsync(ct);
        await SeedEvidenceTypesAsync(db, ct);

        var path = Path.IsPathRooted(options.ObligationsJsonPath)
            ? options.ObligationsJsonPath
            : Path.Combine(AppContext.BaseDirectory, options.ObligationsJsonPath);

        if (!File.Exists(path))
        {
            log.LogWarning("Obligations file not found: {Path}", path);
            return;
        }

        await using var stream = File.OpenRead(path);
        var json = await JsonSerializer.DeserializeAsync<ObligationsFile>(stream, cancellationToken: ct)
                   ?? throw new InvalidOperationException("obveze.json is empty or invalid.");

        await SeedObligationsAsync(db, json.Obligations, ct);
        log.LogInformation("Loaded {Count} obligations from {Path}", json.Obligations.Count, path);
    }

    private static async Task SeedEvidenceTypesAsync(AppDbContext db, CancellationToken ct)
    {
        var existing = await db.EvidenceTypes.ToDictionaryAsync(v => v.Id, ct);
        foreach (var t in EvidenceTypes)
        {
            if (!existing.TryGetValue(t.Id, out var e))
            {
                e = new EvidenceType { Id = t.Id };
                db.EvidenceTypes.Add(e);
            }
            e.Code = t.Code;
            e.Name = t.Name;
            e.InputMode = t.InputMode;
            e.AllowedExtensions = t.AllowedExtensions;
            e.SortOrder = t.SortOrder;
        }
        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedObligationsAsync(AppDbContext db, List<ObligationJson> source, CancellationToken ct)
    {
        var categories = await db.Categories.ToDictionaryAsync(k => k.Name, ct);
        foreach (var name in source.Select(o => o.Category.Trim()).Distinct())
        {
            if (categories.ContainsKey(name)) continue;

            var idx = Array.FindIndex(KnownCategories, k => k.Name == name);
            var category = new Category
            {
                Name = name,
                Code = idx >= 0 ? KnownCategories[idx].Code : $"K{categories.Count + 1:00}",
                SortOrder = idx >= 0 ? idx + 1 : 100 + categories.Count,
            };
            db.Categories.Add(category);
            categories[name] = category;
        }
        await db.SaveChangesAsync(ct);

        var existing = await db.Obligations.Include(o => o.EvidenceSuggestions).ToDictionaryAsync(o => o.Id, ct);
        var counters = new Dictionary<string, int>();

        foreach (var j in source.OrderBy(o => o.Id))
        {
            var category = categories[j.Category.Trim()];
            counters[category.Code] = counters.GetValueOrDefault(category.Code) + 1;

            if (!existing.TryGetValue(j.Id, out var o))
            {
                o = new Obligation { Id = j.Id };
                db.Obligations.Add(o);
            }

            o.Code = $"{category.Code}-{counters[category.Code]:00}";
            o.CategoryId = category.Id;
            o.Name = j.Name;
            o.Description = j.Description;
            o.Source = j.Source;
            o.ReviewIntervalMonths = j.ReviewIntervalMonths > 0 ? j.ReviewIntervalMonths : 12;

            db.EvidenceSuggestions.RemoveRange(o.EvidenceSuggestions);
            o.EvidenceSuggestions = j.EvidenceSuggestions
                .Select((t, i) => new EvidenceSuggestion { Text = t, SortOrder = i + 1 })
                .ToList();
        }

        await db.SaveChangesAsync(ct);
    }

    private sealed class ObligationsFile
    {
        [JsonPropertyName("obveze")] public List<ObligationJson> Obligations { get; set; } = [];
    }

    private sealed class ObligationJson
    {
        [JsonPropertyName("id")] public int Id { get; set; }
        [JsonPropertyName("kategorija")] public string Category { get; set; } = "";
        [JsonPropertyName("naziv")] public string Name { get; set; } = "";
        [JsonPropertyName("opis")] public string Description { get; set; } = "";
        [JsonPropertyName("izvor")] public string Source { get; set; } = "";
        [JsonPropertyName("prijedlozi_dokaza")] public List<string> EvidenceSuggestions { get; set; } = [];
        [JsonPropertyName("interval_pregleda_mjeseci")] public int ReviewIntervalMonths { get; set; }
    }
}
