using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace ReportGenerator.Tests
{
    public class SharedAssetsControllerTests : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly HttpClient _client;

        public SharedAssetsControllerTests(WebApplicationFactory<Program> factory)
        {
            _client = factory.CreateClient();
        }

        [Fact]
        public async Task ListSharedAssets_WhenNoAssets_ReturnsEmptyArray()
        {
            var response = await _client.GetAsync("/assets");
            response.EnsureSuccessStatusCode();

            var assets = await response.Content.ReadFromJsonAsync<string[]>();
            Assert.NotNull(assets);
        }

        [Fact]
        public async Task UploadAndListSharedAsset_Success()
        {
            var assetPath = "test-image.png";
            var content = new ByteArrayContent(new byte[] { 0x89, 0x50, 0x4E, 0x47 });
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");

            var uploadResponse = await _client.PostAsync($"/assets/{assetPath}", content);
            Assert.Equal(HttpStatusCode.NoContent, uploadResponse.StatusCode);

            var listResponse = await _client.GetAsync("/assets");
            listResponse.EnsureSuccessStatusCode();
            var assets = await listResponse.Content.ReadFromJsonAsync<string[]>() ?? Array.Empty<string>();
            Assert.Contains(assetPath, assets);
        }

        [Fact]
        public async Task UploadAndDownloadSharedAsset_Success()
        {
            var assetPath = "test-file.txt";
            var testData = new byte[] { 72, 101, 108, 108, 111 };
            var content = new ByteArrayContent(testData);
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/plain");

            var uploadResponse = await _client.PostAsync($"/assets/{assetPath}", content);
            Assert.Equal(HttpStatusCode.NoContent, uploadResponse.StatusCode);

            var downloadResponse = await _client.GetAsync($"/assets/{assetPath}");
            downloadResponse.EnsureSuccessStatusCode();

            var downloadedData = await downloadResponse.Content.ReadAsByteArrayAsync();
            Assert.Equal(testData, downloadedData);
            Assert.Equal("text/plain", downloadResponse.Content.Headers.ContentType?.MediaType);
        }

        [Fact]
        public async Task DownloadNonExistentSharedAsset_Returns404()
        {
            var response = await _client.GetAsync("/assets/non-existent.txt");
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task UploadSharedAsset_WithAllowedContentTypes_Success()
        {
            var testCases = new[]
            {
                ("image.png", "image/png"),
                ("image.jpg", "image/jpeg"),
                ("image.gif", "image/gif"),
                ("styles.css", "text/css"),
                ("script.js", "application/javascript"),
                ("data.txt", "text/plain"),
                ("binary.bin", "application/octet-stream")
            };

            foreach (var (filename, contentType) in testCases)
            {
                var content = new ByteArrayContent(new byte[] { 1, 2, 3, 4 });
                content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);

                var response = await _client.PostAsync($"/assets/test/{filename}", content);
                Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            }
        }

        [Fact]
        public async Task UploadSharedAsset_WithDisallowedContentType_Returns400()
        {
            var content = new ByteArrayContent(new byte[] { 1, 2, 3 });
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/x-msdownload");

            var response = await _client.PostAsync("/assets/malware.exe", content);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Theory]
        [InlineData("%2E%2E%2Foutside.txt")]
        [InlineData("..%2Foutside.txt")]
        [InlineData("%2E%2E\\outside.txt")]
        public async Task SharedAssetPathTraversal_IsBlocked(string maliciousPath)
        {
            var content = new ByteArrayContent(new byte[] { 1 });
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/plain");

            var uploadResponse = await _client.PostAsync($"/assets/{maliciousPath}", content);
            Assert.Equal(HttpStatusCode.BadRequest, uploadResponse.StatusCode);

            var downloadResponse = await _client.GetAsync($"/assets/{maliciousPath}");
            Assert.Equal(HttpStatusCode.BadRequest, downloadResponse.StatusCode);
        }
    }
}
