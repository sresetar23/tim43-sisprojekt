using Microsoft.Extensions.Options;

namespace EvidencePortal.Api.Services;

public class FileStorage(IOptions<PortalOptions> options, IWebHostEnvironment env)
{
    public string Root => Path.GetFullPath(Path.Combine(env.ContentRootPath, options.Value.UploadsFolder));

    public async Task<string> SaveAsync(IFormFile file, CancellationToken ct)
    {
        Directory.CreateDirectory(Root);
        var name = $"{Guid.NewGuid():N}{Path.GetExtension(file.FileName).ToLowerInvariant()}";
        await using var fs = File.Create(Path.Combine(Root, name));
        await file.CopyToAsync(fs, ct);
        return name;
    }

    public string GetPath(string storedName) => Path.Combine(Root, Path.GetFileName(storedName));

    public bool Exists(string storedName) => File.Exists(GetPath(storedName));

    public void Delete(string? storedName)
    {
        if (string.IsNullOrEmpty(storedName)) return;
        var p = GetPath(storedName);
        if (File.Exists(p)) File.Delete(p);
    }
}
