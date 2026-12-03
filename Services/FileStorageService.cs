namespace EduVerse.Api.Services;

/// <summary>
/// Saves uploaded course files to a folder on disk (setting Storage:UploadsPath, default "uploads").
/// Files are stored under a random generated name, so a user-supplied file name can never
/// escape the folder or overwrite another file.
/// </summary>
public class FileStorageService
{
    public string Root { get; }
    public long MaxBytes { get; }
    private readonly HashSet<string> _allowed;

    public FileStorageService(IConfiguration config, IWebHostEnvironment env)
    {
        var path = config["Storage:UploadsPath"];
        if (string.IsNullOrWhiteSpace(path)) path = "uploads";
        Root = Path.IsPathRooted(path) ? path : Path.Combine(env.ContentRootPath, path);
        Directory.CreateDirectory(Root);

        var mb = config.GetValue<int?>("Storage:MaxFileSizeMb") ?? 20;
        MaxBytes = mb * 1024L * 1024L;

        var exts = config.GetSection("Storage:AllowedExtensions").Get<string[]>();
        if (exts == null || exts.Length == 0)
        {
            exts = new[] { ".pdf", ".txt", ".md", ".docx", ".pptx", ".png", ".jpg", ".jpeg" };
        }
        _allowed = new HashSet<string>(exts.Select(e => e.ToLowerInvariant()));
    }

    /// <summary>Returns an error message, or null when the file is acceptable.</summary>
    public string? Validate(IFormFile file)
    {
        if (file.Length == 0) return "The file is empty.";
        if (file.Length > MaxBytes) return $"The file is larger than {MaxBytes / (1024 * 1024)} MB.";
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!_allowed.Contains(ext)) return $"File type '{ext}' is not allowed. Allowed: {string.Join(", ", _allowed)}";
        return null;
    }

    public async Task<string> SaveAsync(IFormFile file)
    {
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var storedName = Guid.NewGuid().ToString("N") + ext;
        await using var stream = new FileStream(Path.Combine(Root, storedName), FileMode.Create);
        await file.CopyToAsync(stream);
        return storedName;
    }

    public string FullPath(string storedName) => Path.Combine(Root, Path.GetFileName(storedName));

    public bool Exists(string storedName) => File.Exists(FullPath(storedName));

    public void Delete(string storedName)
    {
        var p = FullPath(storedName);
        if (File.Exists(p)) File.Delete(p);
    }
}
