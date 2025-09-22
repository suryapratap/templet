using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;
using ReportGenerator.Models;

namespace ReportGenerator.Tests
{
    public class ReportApiE2ETests : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly HttpClient _client;

        public ReportApiE2ETests(WebApplicationFactory<Program> factory)
        {
            _client = factory.CreateClient();
        }

        [Fact]
        public async Task CreateAndGetReport_E2E()
        {
            var request = new ReportRequest { ReportName = "E2E Report", Template = "<html>{{data}}</html>" };
            var createResponse = await _client.PostAsJsonAsync("/reports", request);
            createResponse.EnsureSuccessStatusCode();
            var reportId = await createResponse.Content.ReadFromJsonAsync<Guid>()!;

            var getResponse = await _client.GetAsync($"/reports/{reportId}");
            getResponse.EnsureSuccessStatusCode();
            var template = await getResponse.Content.ReadAsStringAsync();
            Assert.Contains("<html", template);
        }

        [Fact]
        public async Task GenerateHtmlAndPdf_E2E()
        {
            var request = new ReportRequest { ReportName = "E2E Report", Template = "<html>{{data}}</html>" };
            var createResponse = await _client.PostAsJsonAsync("/reports", request);
            createResponse.EnsureSuccessStatusCode();
            var reportId = await createResponse.Content.ReadFromJsonAsync<Guid>()!;

            var data = new ReportData();
            var htmlResponse = await _client.PostAsJsonAsync($"/reports/{reportId}/html", data);
            htmlResponse.EnsureSuccessStatusCode();
            var html = await htmlResponse.Content.ReadAsStringAsync();
            Assert.Contains("<html", html);

            var pdfResponse = await _client.PostAsJsonAsync($"/reports/{reportId}/pdf", data);
            pdfResponse.EnsureSuccessStatusCode();
            Assert.Equal("application/pdf", pdfResponse.Content.Headers.ContentType?.MediaType);
        }

        // Add more E2E tests for template update and asset management endpoints as you implement them
        [Fact]
        public async Task AssetUploadListDownload_E2E()
        {
            var request = new ReportRequest { ReportName = "Asset Report", Template = "<html></html>" };
            var createResponse = await _client.PostAsJsonAsync("/reports", request);
            createResponse.EnsureSuccessStatusCode();
            var reportId = await createResponse.Content.ReadFromJsonAsync<Guid>()!;

            // Upload an asset
            var assetPath = "images/logo.png";
            var content = new ByteArrayContent(new byte[] { 1, 2, 3, 4 });
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
            var uploadResponse = await _client.PostAsync($"/reports/{reportId}/assets/{assetPath}", content);
            uploadResponse.EnsureSuccessStatusCode();

            // List assets
            var listResponse = await _client.GetAsync($"/reports/{reportId}/assets");
            listResponse.EnsureSuccessStatusCode();
            var files = await listResponse.Content.ReadFromJsonAsync<string[]>() ?? Array.Empty<string>();
            Assert.Contains("images/logo.png", files);

            // Download asset
            var downloadResponse = await _client.GetAsync($"/reports/{reportId}/assets/{assetPath}");
            downloadResponse.EnsureSuccessStatusCode();
            var bytes = await downloadResponse.Content.ReadAsByteArrayAsync();
            Assert.Equal(4, bytes.Length);
        }

        [Fact]
        public async Task ReportAsset_PathTraversal_IsBlocked()
        {
            var request = new ReportRequest { ReportName = "Traversal Report", Template = "<html></html>" };
            var createResponse = await _client.PostAsJsonAsync("/reports", request);
            createResponse.EnsureSuccessStatusCode();
            var reportId = await createResponse.Content.ReadFromJsonAsync<Guid>()!;

            // Attempt directory traversal
            var payload = new ByteArrayContent(new byte[] { 1 });
            payload.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
            var badPath = "%2E%2E%2Foutside.txt"; // encoded ../outside.txt so the client does not normalize it away
            var uploadResponse = await _client.PostAsync($"/reports/{reportId}/assets/{badPath}", payload);
            Assert.Equal(HttpStatusCode.BadRequest, uploadResponse.StatusCode);
        }

        [Fact]
        public async Task SharedAsset_PathTraversal_IsBlocked()
        {
            var payload = new ByteArrayContent(new byte[] { 1 });
            payload.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
            var badPath = "%2E%2E%2Foutside.txt"; // encoded ../outside.txt so the client does not normalize it away
            var uploadResponse = await _client.PostAsync($"/assets/{badPath}", payload);
            Assert.Equal(HttpStatusCode.BadRequest, uploadResponse.StatusCode);
        }

        [Fact]
        public async Task Upload_DisallowedMime_IsRejected()
        {
            var request = new ReportRequest { ReportName = "Mime Report", Template = "<html></html>" };
            var createResponse = await _client.PostAsJsonAsync("/reports", request);
            createResponse.EnsureSuccessStatusCode();
            var reportId = await createResponse.Content.ReadFromJsonAsync<Guid>()!;

            // attempt upload with disallowed mime (e.g., application/x-msdownload)
            var payload = new ByteArrayContent(new byte[] { 1, 2, 3 });
            payload.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/x-msdownload");
            var uploadResponse = await _client.PostAsync($"/reports/{reportId}/assets/malware.exe", payload);
            Assert.Equal(HttpStatusCode.BadRequest, uploadResponse.StatusCode);
        }
    }
}
