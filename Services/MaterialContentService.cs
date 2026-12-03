using EduVerse.Api.Models;

namespace EduVerse.Api.Services;

/// <summary>
/// Turns uploaded materials into Gemini "parts" so the AI can read them.
/// - .txt / .md / .csv : the text is sent (first 40,000 characters of each file)
/// - .pdf              : the file is sent to Gemini directly (up to 10 MB)
/// - anything else (docx, pptx, images) cannot be read yet and is reported as skipped.
/// </summary>
public class MaterialContentService
{
    private const int MaxTextChars = 40_000;
    private const long MaxPdfBytes = 10L * 1024 * 1024;
    private readonly FileStorageService _storage;

    public MaterialContentService(FileStorageService storage)
    {
        _storage = storage;
    }

    public async Task<(List<object> Parts, List<string> Used, List<string> Skipped)> BuildPartsAsync(IEnumerable<Material> materials)
    {
        var parts = new List<object>();
        var used = new List<string>();
        var skipped = new List<string>();

        foreach (var m in materials)
        {
            var ext = Path.GetExtension(m.OriginalFileName).ToLowerInvariant();
            if (!_storage.Exists(m.FilePath))
            {
                skipped.Add(m.Title + " (file missing on disk)");
                continue;
            }

            if (ext == ".txt" || ext == ".md" || ext == ".csv")
            {
                var text = await File.ReadAllTextAsync(_storage.FullPath(m.FilePath));
                if (text.Length > MaxTextChars) text = text.Substring(0, MaxTextChars);
                parts.Add(new { text = "=== Material: " + m.Title + " ===\n" + text });
                used.Add(m.Title);
            }
            else if (ext == ".pdf" && m.SizeBytes <= MaxPdfBytes)
            {
                var bytes = await File.ReadAllBytesAsync(_storage.FullPath(m.FilePath));
                parts.Add(new { text = "=== Material (PDF): " + m.Title + " ===" });
                parts.Add(new { inlineData = new { mimeType = "application/pdf", data = Convert.ToBase64String(bytes) } });
                used.Add(m.Title);
            }
            else
            {
                skipped.Add(m.Title + " (" + ext + " files cannot be read by the AI yet; use .txt, .md or .pdf)");
            }
        }

        return (parts, used, skipped);
    }
}
