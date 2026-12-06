using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;

namespace AquaNepal.Tests.Services;

public class ProductImageStorageTests : IDisposable
{
    private static readonly byte[] PngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private readonly string _webRoot = Path.Combine(
        Path.GetTempPath(), "aquanepal-image-tests-" + Guid.NewGuid().ToString("N"));

    private ProductImageStorage CreateStorage() => new(
        new TestWebHostEnvironment { WebRootPath = _webRoot },
        NullLogger<ProductImageStorage>.Instance);

    [Fact]
    public async Task A_png_is_saved_under_the_public_product_folder_with_a_generated_name()
    {
        var storage = CreateStorage();
        var file = new FormFile(new MemoryStream(PngBytes), 0, PngBytes.Length, "ImageFile", "my photo.PNG");

        var result = await storage.SaveAsync(file);

        Assert.True(result.Succeeded, result.Error);
        Assert.NotNull(result.Path);
        Assert.StartsWith(ProductImageStorage.PublicFolder, result.Path);
        Assert.EndsWith(".png", result.Path);
        Assert.DoesNotContain("my photo", result.Path);

        var stored = Path.Combine(_webRoot, "images", "products", Path.GetFileName(result.Path!));
        Assert.True(File.Exists(stored));
        Assert.Equal(PngBytes, await File.ReadAllBytesAsync(stored));
    }

    [Fact]
    public async Task A_file_that_is_not_an_allowed_image_is_rejected()
    {
        var storage = CreateStorage();
        var bytes = System.Text.Encoding.UTF8.GetBytes("not an image");

        var wrongExtension = await storage.SaveAsync(
            new FormFile(new MemoryStream(bytes), 0, bytes.Length, "ImageFile", "photo.gif"));
        var disguised = await storage.SaveAsync(
            new FormFile(new MemoryStream(bytes), 0, bytes.Length, "ImageFile", "photo.jpg"));

        Assert.False(wrongExtension.Succeeded);
        Assert.False(disguised.Succeeded);
        Assert.False(Directory.Exists(Path.Combine(_webRoot, "images")));
    }

    [Fact]
    public async Task An_oversized_file_is_rejected()
    {
        var storage = CreateStorage();
        var bytes = new byte[ProductImageStorage.MaxBytes + 1];
        bytes[0] = 0xFF;
        bytes[1] = 0xD8;
        bytes[2] = 0xFF;

        var result = await storage.SaveAsync(
            new FormFile(new MemoryStream(bytes), 0, bytes.Length, "ImageFile", "huge.jpg"));

        Assert.False(result.Succeeded);
        Assert.Contains("5 MB", result.Error);
    }

    [Fact]
    public void Stored_paths_cannot_escape_the_product_folder()
    {
        Assert.True(ProductImageStorage.IsStoredPath("/images/products/20261206-abc.png"));
        Assert.True(ProductImageStorage.IsStoredPath("/images/products/lighting.jpg"));
        Assert.False(ProductImageStorage.IsStoredPath("/images/products/../appsettings.json"));
        Assert.False(ProductImageStorage.IsStoredPath("/images/products/../../wwwroot/x.png"));
        Assert.False(ProductImageStorage.IsStoredPath("C:\\Windows\\win.ini"));
        Assert.False(ProductImageStorage.IsStoredPath("/images/products/photo.gif"));
        Assert.False(ProductImageStorage.IsStoredPath("/uploads/photo.png"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_webRoot))
        {
            Directory.Delete(_webRoot, recursive: true);
        }
    }

    private sealed class TestWebHostEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "AquaNepal.Tests";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = string.Empty;
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
