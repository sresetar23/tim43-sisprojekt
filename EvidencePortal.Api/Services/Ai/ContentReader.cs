using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using EvidencePortal.Api.Models;
using Microsoft.Extensions.Options;

namespace EvidencePortal.Api.Services.Ai;

public sealed record PreparedContent(List<object> Parts, bool ContentRead, bool HasAttachments, string? Note);

public class ContentReader(FileStorage storage, IOptionsMonitor<OpenAiOptions> options)
{
    private static readonly HashSet<string> Images = [".png", ".jpg", ".jpeg", ".gif", ".webp"];
    private static readonly HashSet<string> TextExtensions =
        [".txt", ".csv", ".log", ".conf", ".cfg", ".config", ".json", ".yaml", ".yml", ".xml", ".ini", ".rules", ".md"];

    public async Task<PreparedContent> PrepareAsync(Evidence e, bool withoutAttachments, CancellationToken ct)
    {
        var o = options.CurrentValue;
        var parts = new List<object>();
        var contentRead = false;
        var hasAttachments = false;
        string? note = null;

        var header = new StringBuilder()
            .AppendLine("EVIDENCE:")
            .AppendLine($"Evidence type: {e.EvidenceType.Name}")
            .AppendLine($"Name: {e.Name}")
            .AppendLine($"Evidence date: {e.Date:yyyy-MM-dd}");
        if (!string.IsNullOrWhiteSpace(e.Description)) header.AppendLine($"User note: {e.Description}");
        parts.Add(Text(header.ToString()));

        if (!string.IsNullOrWhiteSpace(e.Text))
        {
            parts.Add(Text("EVIDENCE CONTENT (text):\n" + Truncate(e.Text, o.MaxTextChars)));
            contentRead = true;
        }

        if (!string.IsNullOrWhiteSpace(e.Url))
        {
            parts.Add(Text($"LINK: {e.Url}\n(The page content was not fetched; judge by the address, name and description.)"));
            note = "Za poveznice se šalje samo adresa, a sadržaj stranice se ne dohvaća.";
        }

        if (e.FileStoredName is not null && storage.Exists(e.FileStoredName))
        {
            var path = storage.GetPath(e.FileStoredName);
            var name = e.FileOriginalName ?? e.FileStoredName;
            var ext = Path.GetExtension(name).ToLowerInvariant();
            var size = new FileInfo(path).Length;
            var maxAttachment = o.MaxAttachmentSizeMb * 1024L * 1024L;
            var mayAttach = o.SendFiles && !withoutAttachments && size <= maxAttachment;

            parts.Add(Text($"FILE: {name} ({size / 1024} KB)"));

            try
            {
                if (Images.Contains(ext) && mayAttach)
                {
                    var b64 = Convert.ToBase64String(await File.ReadAllBytesAsync(path, ct));
                    var mime = ext switch { ".png" => "image/png", ".gif" => "image/gif", ".webp" => "image/webp", _ => "image/jpeg" };
                    parts.Add(new { type = "image_url", image_url = new { url = $"data:{mime};base64,{b64}" } });
                    contentRead = hasAttachments = true;
                }
                else if (ext == ".pdf" && mayAttach)
                {
                    var b64 = Convert.ToBase64String(await File.ReadAllBytesAsync(path, ct));
                    parts.Add(new { type = "file", file = new { filename = name, file_data = $"data:application/pdf;base64,{b64}" } });
                    contentRead = hasAttachments = true;
                }
                else if (TextExtensions.Contains(ext))
                {
                    parts.Add(Text("FILE CONTENT:\n" + await ReadTextAsync(path, o.MaxTextChars, ct)));
                    contentRead = true;
                }
                else if (ExtractOfficeText(path, ext) is { Length: > 0 } office)
                {
                    parts.Add(Text("FILE CONTENT (extracted text):\n" + Truncate(office, o.MaxTextChars)));
                    contentRead = true;
                }
                else
                {
                    note = (Images.Contains(ext) || ext == ".pdf")
                        ? "Datoteka nije poslana modelu (slanje datoteka je isključeno ili je datoteka prevelika)."
                        : $"Sadržaj datoteka vrste {ext} nije moguće pročitati.";
                }
            }
            catch (Exception ex) when (ex is InvalidDataException or System.Xml.XmlException or IOException)
            {
                note = $"Datoteku nije bilo moguće pročitati ({ex.GetType().Name}).";
            }
        }

        if (!contentRead)
        {
            parts.Add(Text("NOTE: The evidence content is not available; judge only by type, name and description."));
            note ??= "Procjena se temelji samo na nazivu i opisu dokaza.";
        }

        return new PreparedContent(parts, contentRead, hasAttachments, note);
    }

    private static object Text(string t) => new { type = "text", text = t };

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..max] + $"\n[… truncated, first {max} characters shown]";

    private static async Task<string> ReadTextAsync(string path, int max, CancellationToken ct)
    {
        using var r = new StreamReader(path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var buffer = new char[max + 1];
        var read = await r.ReadBlockAsync(buffer.AsMemory(), ct);
        var text = new string(buffer, 0, Math.Min(read, max));
        return read > max ? text + $"\n[… truncated, first {max} characters shown]" : text;
    }

    private static string? ExtractOfficeText(string path, string ext)
    {
        (Func<string, bool> Entries, string Element)? format = ext switch
        {
            ".docx" => (n => n == "word/document.xml", "p"),
            ".pptx" => (n => n.StartsWith("ppt/slides/slide") && n.EndsWith(".xml"), "p"),
            ".xlsx" => (n => n == "xl/sharedStrings.xml", "si"),
            ".odt" or ".ods" or ".odp" => (n => n == "content.xml", "p"),
            _ => null,
        };
        if (format is null) return null;

        using var zip = ZipFile.OpenRead(path);
        var sb = new StringBuilder();
        var entries = zip.Entries
            .Where(e => format.Value.Entries(e.FullName))
            .OrderBy(e => e.FullName.Length).ThenBy(e => e.FullName);

        foreach (var entry in entries)
        {
            if (entry.Length > 50 * 1024 * 1024) continue;
            using var s = entry.Open();
            var xml = XDocument.Load(s);
            foreach (var el in xml.Descendants().Where(x => x.Name.LocalName == format.Value.Element))
            {
                var text = string.Concat(el.DescendantNodes().OfType<XText>().Select(t => t.Value)).Trim();
                if (text.Length > 0) sb.AppendLine(text);
            }
            if (sb.Length > 200_000) break;
        }
        return sb.ToString();
    }
}
