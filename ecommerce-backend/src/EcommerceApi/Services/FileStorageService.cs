using EcommerceApi.Interfaces;

namespace EcommerceApi.Services;

public class FileStorageService : IFileStorageService
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/jpg", "image/png", "image/webp"
    };

    private const long MaxFileBytes = 5 * 1024 * 1024; // 5 MB
    private readonly IWebHostEnvironment _env;

    public FileStorageService(IWebHostEnvironment env)
    {
        _env = env;
    }

    public async Task<string> SaveProductImageAsync(IFormFile file, string baseUrl)
    {
        if (file == null || file.Length == 0)
            throw new ArgumentException("Image file is required.");

        if (file.Length > MaxFileBytes)
            throw new ArgumentException("Image file size cannot exceed 5 MB.");

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrEmpty(ext) || !AllowedExtensions.Contains(ext))
            throw new ArgumentException("Only .jpg, .jpeg, .png, and .webp images are allowed.");

        if (!string.IsNullOrWhiteSpace(file.ContentType) && !AllowedContentTypes.Contains(file.ContentType))
            throw new ArgumentException("Unsupported image content type.");

        await using var input = file.OpenReadStream();
        var header = new byte[12];
        var bytesRead = await input.ReadAsync(header.AsMemory(0, header.Length));
        if (!HasValidImageSignature(ext, header, bytesRead))
            throw new ArgumentException("File contents do not match a valid JPEG, PNG, or WebP image.");

        input.Position = 0;

        var webRoot = _env.WebRootPath ?? Path.Combine(_env.ContentRootPath, "wwwroot");
        var uploadDir = Path.Combine(webRoot, "uploads", "products");
        Directory.CreateDirectory(uploadDir);

        var fileName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var fullPath = Path.Combine(uploadDir, fileName);

        await using var stream = new FileStream(fullPath, FileMode.CreateNew);
        await input.CopyToAsync(stream);

        return string.IsNullOrWhiteSpace(baseUrl)
            ? $"/uploads/products/{fileName}"
            : $"{baseUrl.TrimEnd('/')}/uploads/products/{fileName}";
    }

    private static bool HasValidImageSignature(string ext, byte[] header, int bytesRead)
    {
        if (ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
        {
            return bytesRead >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
        }

        if (ext.Equals(".png", StringComparison.OrdinalIgnoreCase))
        {
            return bytesRead >= 8 &&
                   header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                   header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A;
        }

        if (ext.Equals(".webp", StringComparison.OrdinalIgnoreCase))
        {
            return bytesRead >= 12 &&
                   header[0] == (byte)'R' && header[1] == (byte)'I' && header[2] == (byte)'F' && header[3] == (byte)'F' &&
                   header[8] == (byte)'W' && header[9] == (byte)'E' && header[10] == (byte)'B' && header[11] == (byte)'P';
        }

        return false;
    }
}
