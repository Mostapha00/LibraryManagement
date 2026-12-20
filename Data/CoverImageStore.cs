using System.Text.RegularExpressions;

namespace LibraryManagement.Data;

// Saves book cover photos under wwwroot/images/books and serves them as /images/books/<name>.
// The file type is read from the file's first bytes, not from its name, and every upload gets
// a new random name, so a browser-supplied file name never reaches the disk.
public sealed partial class CoverImageStore
{
    public const long MaxBytes = 5 * 1024 * 1024;
    public const string Accept = "image/jpeg,image/png,image/webp,image/gif";
    private const string WebFolder = "/images/books/";

    private readonly string _folder;

    public CoverImageStore(IWebHostEnvironment environment)
    {
        _folder = Path.Combine(environment.WebRootPath, "images", "books");
    }

    // Returns an error message for the person filling in the form, or null when the file is fine.
    public static string? Check(IFormFile file)
    {
        if (file.Length == 0) return "The chosen photo is empty. Choose another file.";
        if (file.Length > MaxBytes) return "The cover photo must be 5 MB or smaller.";
        return ExtensionFor(file) is null ? "Choose a JPEG, PNG, WebP or GIF picture for the cover." : null;
    }

    public async Task<string> SaveAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        var extension = ExtensionFor(file) ?? throw new InvalidOperationException("Check the file before saving it.");
        Directory.CreateDirectory(_folder);
        var name = $"{Guid.NewGuid():N}{extension}";
        await using (var output = new FileStream(Path.Combine(_folder, name), FileMode.CreateNew))
            await file.CopyToAsync(output, cancellationToken);
        return WebFolder + name;
    }

    // Removes a photo this store saved earlier. Any other path (a shipped sample cover,
    // a typo, an attempt to escape the folder) is left alone.
    public void Delete(string? webPath)
    {
        if (string.IsNullOrEmpty(webPath) || !UploadedName().IsMatch(webPath)) return;
        try { File.Delete(Path.Combine(_folder, webPath[WebFolder.Length..])); }
        catch (IOException) { /* still open somewhere; it is only an orphaned picture */ }
        catch (UnauthorizedAccessException) { }
    }

    private static string? ExtensionFor(IFormFile file)
    {
        Span<byte> head = stackalloc byte[12];
        using var stream = file.OpenReadStream();
        var read = stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
        head = head[..read];

        if (head.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF })) return ".jpg";
        if (head.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return ".png";
        if (head.StartsWith("GIF87a"u8) || head.StartsWith("GIF89a"u8)) return ".gif";
        if (read >= 12 && head[..4].SequenceEqual("RIFF"u8) && head[8..12].SequenceEqual("WEBP"u8)) return ".webp";
        return null;
    }

    [GeneratedRegex(@"^/images/books/[0-9a-f]{32}\.(jpg|png|gif|webp)$")]
    private static partial Regex UploadedName();
}
