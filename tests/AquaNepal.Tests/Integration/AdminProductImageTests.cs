using System.Net;
using System.Net.Http.Headers;
using AquaNepal.Web.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AquaNepal.Tests.Integration;

/// <summary>
/// Drives the admin product form through the real HTTP pipeline: a photo is
/// uploaded when a product is added, kept when the product is saved without a
/// new file, and replaced when another file is chosen.
/// </summary>
public class AdminProductImageTests : IClassFixture<AquaNepalWebAppFactory>
{
    private static readonly byte[] PngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private readonly AquaNepalWebAppFactory _factory;

    public AdminProductImageTests(AquaNepalWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task A_photo_is_uploaded_on_create_kept_on_edit_and_replaced_by_a_new_upload()
    {
        using var client = _factory.CreateTestClient();
        await client.SignInAsync(AquaNepalWebAppFactory.AdminEmail, AquaNepalWebAppFactory.AdminPassword);

        var slug = "upload-test-" + Guid.NewGuid().ToString("N")[..8];
        var webRoot = _factory.Services.GetRequiredService<IWebHostEnvironment>().WebRootPath;
        var createdFiles = new List<string>();
        var productId = 0;

        try
        {
            int categoryId;

            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                categoryId = await db.ProductCategories
                    .OrderBy(category => category.SortOrder)
                    .Select(category => category.Id)
                    .FirstAsync();
            }

            // Create with an uploaded photo.
            var token = await client.GetAntiforgeryTokenAsync("/Admin/Inventory/Create");
            using var createForm = ProductForm(
                name: "Upload Test Fish", slug: slug, categoryId: categoryId, token: token, image: PngBytes);
            var createResponse = await client.PostAsync("/Admin/Inventory/Create", createForm);

            Assert.Equal(HttpStatusCode.Redirect, createResponse.StatusCode);

            string firstPath;

            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var product = await db.Products.AsNoTracking().SingleAsync(entry => entry.Slug == slug);
                productId = product.Id;
                firstPath = product.ImagePath ?? string.Empty;
            }

            Assert.StartsWith("/images/products/", firstPath);
            var firstFile = StoredFile(webRoot, firstPath);
            createdFiles.Add(firstFile);
            Assert.True(File.Exists(firstFile), $"Expected the uploaded photo at {firstFile}.");

            // The upload is shown on both public pages.
            var detailPage = await client.GetAsync($"/products/{slug}");
            Assert.Equal(HttpStatusCode.OK, detailPage.StatusCode);
            Assert.Contains(firstPath, await detailPage.Content.ReadAsStringAsync());

            var listingPage = await client.GetAsync("/products");
            Assert.Equal(HttpStatusCode.OK, listingPage.StatusCode);
            Assert.Contains(firstPath, await listingPage.Content.ReadAsStringAsync());

            // Edit without choosing a new file: the existing photo must stay.
            var editToken = await client.GetAntiforgeryTokenAsync($"/Admin/Inventory/Edit/{productId}");
            using var editForm = ProductForm(
                name: "Upload Test Fish Updated", slug: slug, categoryId: categoryId,
                token: editToken, image: null, productId: productId, imagePath: firstPath);
            var editResponse = await client.PostAsync("/Admin/Inventory/Edit", editForm);

            Assert.Equal(HttpStatusCode.Redirect, editResponse.StatusCode);

            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var product = await db.Products.AsNoTracking().SingleAsync(entry => entry.Id == productId);
                Assert.Equal(firstPath, product.ImagePath);
                Assert.Equal("Upload Test Fish Updated", product.Name);
            }

            // Edit with another file: the photo is replaced.
            var replaceToken = await client.GetAntiforgeryTokenAsync($"/Admin/Inventory/Edit/{productId}");
            using var replaceForm = ProductForm(
                name: "Upload Test Fish Updated", slug: slug, categoryId: categoryId,
                token: replaceToken, image: PngBytes, productId: productId, imagePath: firstPath);
            var replaceResponse = await client.PostAsync("/Admin/Inventory/Edit", replaceForm);

            Assert.Equal(HttpStatusCode.Redirect, replaceResponse.StatusCode);

            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var product = await db.Products.AsNoTracking().SingleAsync(entry => entry.Id == productId);
                var replacedPath = product.ImagePath ?? string.Empty;

                Assert.StartsWith("/images/products/", replacedPath);
                Assert.NotEqual(firstPath, replacedPath);
                createdFiles.Add(StoredFile(webRoot, replacedPath));
                Assert.True(File.Exists(createdFiles[^1]));
            }
        }
        finally
        {
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var product = await db.Products
                    .Include(entry => entry.StockMovements)
                    .FirstOrDefaultAsync(entry => entry.Id == productId);

                if (product is not null)
                {
                    db.Products.Remove(product);
                    await db.SaveChangesAsync();
                }
            }

            foreach (var file in createdFiles.Where(File.Exists))
            {
                File.Delete(file);
            }
        }
    }

    [Fact]
    public async Task A_non_image_file_is_rejected_and_no_product_is_saved()
    {
        using var client = _factory.CreateTestClient();
        await client.SignInAsync(AquaNepalWebAppFactory.AdminEmail, AquaNepalWebAppFactory.AdminPassword);

        var slug = "upload-bad-" + Guid.NewGuid().ToString("N")[..8];
        int categoryId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            categoryId = await db.ProductCategories
                .OrderBy(category => category.SortOrder)
                .Select(category => category.Id)
                .FirstAsync();
        }

        var token = await client.GetAntiforgeryTokenAsync("/Admin/Inventory/Create");
        using var form = ProductForm(
            name: "Bad Upload", slug: slug, categoryId: categoryId, token: token,
            image: System.Text.Encoding.UTF8.GetBytes("not really an image"),
            fileName: "photo.png");

        var response = await client.PostAsync("/Admin/Inventory/Create", form);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("not a valid JPG, PNG or WEBP image", html);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.False(await db.Products.AnyAsync(entry => entry.Slug == slug));
        }
    }

    private static MultipartFormDataContent ProductForm(
        string name,
        string slug,
        int categoryId,
        string token,
        byte[]? image,
        string fileName = "photo.png",
        int? productId = null,
        string? imagePath = null)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(name), "Name" },
            { new StringContent(slug), "Slug" },
            { new StringContent(categoryId.ToString()), "CategoryId" },
            { new StringContent("A test product with an uploaded photo."), "Description" },
            { new StringContent("1500"), "Price" },
            { new StringContent("TEST-1"), "Sku" },
            { new StringContent("3"), "LowStockThreshold" },
            { new StringContent("true"), "IsActive" },
            { new StringContent("0"), "OpeningStock" },
            { new StringContent(token), "__RequestVerificationToken" }
        };

        if (productId is not null)
        {
            form.Add(new StringContent(productId.Value.ToString()), "Id");
            form.Add(new StringContent(imagePath ?? string.Empty), "ImagePath");
        }

        if (image is not null)
        {
            var content = new ByteArrayContent(image);
            content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(content, "ImageFile", fileName);
        }

        return form;
    }

    private static string StoredFile(string webRoot, string publicPath) =>
        Path.Combine(webRoot, publicPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
}
