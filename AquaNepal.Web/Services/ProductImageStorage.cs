using Microsoft.AspNetCore.Http;

namespace AquaNepal.Web.Services;

/// <summary>The outcome of saving an uploaded product photo.</summary>
public sealed record ProductImageResult(bool Succeeded, string? Path, string? Error)
{
    public static ProductImageResult Ok(string path) => new(true, path, null);

    public static ProductImageResult Fail(string error) => new(false, null, error);
}

public interface IProductImageStorage
{
    Task<ProductImageResult> SaveAsync(IFormFile file, CancellationToken cancellationToken = default);
}

/// <summary>
/// Stores an admin's product photo under wwwroot/images/products. The client's
/// file name is never used: the extension is checked against a short allow-list,
/// the bytes are checked so a renamed non-image is rejected, and the file is
/// written under a generated name inside the products folder.
/// </summary>
public sealed class ProductImageStorage : IProductImageStorage
{
    public const long MaxBytes = 5 * 1024 * 1024;
    public const string PublicFolder = "/images/products/";

    private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<ProductImageStorage> _logger;

    public ProductImageStorage(IWebHostEnvironment environment, ILogger<ProductImageStorage> logger)
    {
        _environment = environment;
        _logger = logger;
    }

    public async Task<ProductImageResult> SaveAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        if (file.Length <= 0)
        {
            return ProductImageResult.Fail("Choose an image file to upload.");
        }

        if (file.Length > MaxBytes)
        {
            return ProductImageResult.Fail("The image is larger than 5 MB. Choose a smaller photo.");
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();

        if (!AllowedExtensions.Contains(extension))
        {
            return ProductImageResult.Fail("Upload a JPG, JPEG, PNG or WEBP image.");
        }

        if (!await HasMatchingSignatureAsync(file, extension, cancellationToken))
        {
            return ProductImageResult.Fail("That file is not a valid JPG, PNG or WEBP image.");
        }

        var folder = Path.Combine(_environment.WebRootPath, "images", "products");
        Directory.CreateDirectory(folder);

        // A generated name keeps two uploads from ever overwriting each other and
        // means nothing from the client's path is used on disk.
        var fileName = $"{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(folder, fileName);

        await using (var stream = new FileStream(fullPath, FileMode.CreateNew))
        {
            await file.CopyToAsync(stream, cancellationToken);
        }

        _logger.LogInformation("Saved product image {FileName}.", fileName);
        return ProductImageResult.Ok(PublicFolder + fileName);
    }

    /// <summary>
    /// True for a path this application produced: inside the public product
    /// folder, a plain file name, and one of the allowed image extensions.
    /// </summary>
    public static bool IsStoredPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) ||
            !path.StartsWith(PublicFolder, StringComparison.Ordinal))
        {
            return false;
        }

        var fileName = path[PublicFolder.Length..];

        if (fileName.Length == 0 ||
            fileName.Contains('/') ||
            fileName.Contains('\\') ||
            fileName.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        return AllowedExtensions.Contains(Path.GetExtension(fileName).ToLowerInvariant());
    }

    private static async Task<bool> HasMatchingSignatureAsync(
        IFormFile file,
        string extension,
        CancellationToken cancellationToken)
    {
        var header = new byte[12];

        await using var stream = file.OpenReadStream();
        var read = await stream.ReadAsync(header.AsMemory(), cancellationToken);

        return extension switch
        {
            ".png" => read >= 8 && header[0] == 0x89 && header[1] == 0x50 &&
                      header[2] == 0x4E && header[3] == 0x47,
            ".webp" => read >= 12 && header[0] == (byte)'R' && header[1] == (byte)'I' &&
                       header[2] == (byte)'F' && header[3] == (byte)'F' &&
                       header[8] == (byte)'W' && header[9] == (byte)'E' &&
                       header[10] == (byte)'B' && header[11] == (byte)'P',
            _ => read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF
        };
    }
}
