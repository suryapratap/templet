using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;
using ReportGenerator.Models;

namespace ReportGenerator.Tests
{
    public class ErrorScenarioTests : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly HttpClient _client;

        public ErrorScenarioTests(WebApplicationFactory<Program> factory)
        {
            _client = factory.CreateClient();
        }

        [Fact]
        public async Task GetNonExistentReport_Returns404()
        {
            var nonExistentId = Guid.NewGuid();
            var response = await _client.GetAsync($"/reports/{nonExistentId}");
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task GenerateHtmlForNonExistentReport_Returns404()
        {
            var nonExistentId = Guid.NewGuid();
            var data = new ReportData();
            var response = await _client.PostAsJsonAsync($"/reports/{nonExistentId}/html", data);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task GeneratePdfForNonExistentReport_Returns404()
        {
            var nonExistentId = Guid.NewGuid();
            var data = new ReportData();
            var response = await _client.PostAsJsonAsync($"/reports/{nonExistentId}/pdf", data);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task UpdateNonExistentReport_Returns404()
        {
            var nonExistentId = Guid.NewGuid();
            var request = new ReportRequest { ReportName = "Updated", Template = "<h1>Updated</h1>" };
            var response = await _client.PostAsJsonAsync($"/reports/{nonExistentId}", request);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task CreateReportWithInvalidJson_Returns400()
        {
            var invalidJson = "{\"reportName\": \"Test\", \"template\": }"; // Invalid JSON
            var content = new StringContent(invalidJson, Encoding.UTF8, "application/json");
            var response = await _client.PostAsync("/reports", content);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task CreateReportWithMissingFields_HandledGracefully()
        {
            var incompleteRequest = new { reportName = "Test" }; // Missing template
            var response = await _client.PostAsJsonAsync("/reports", incompleteRequest);

            // Should either succeed with empty template or return appropriate status
            Assert.True(response.StatusCode == HttpStatusCode.Created ||
                       response.StatusCode == HttpStatusCode.OK ||
                       response.StatusCode == HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task GenerateHtmlWithInvalidTemplate_HandledGracefully()
        {
            var request = new ReportRequest
            {
                ReportName = "Invalid Template Test",
                Template = "{{#each unclosedloop}}<li>{{item}}" // Malformed Handlebars
            };

            var createResponse = await _client.PostAsJsonAsync("/reports", request);
            createResponse.EnsureSuccessStatusCode();
            var reportId = await createResponse.Content.ReadFromJsonAsync<Guid>();

            var data = new ReportData
            {
                Data = new System.Collections.Generic.Dictionary<string, object>
                {
                    { "unclosedloop", new[] { "item1", "item2" } }
                }
            };

            var htmlResponse = await _client.PostAsJsonAsync($"/reports/{reportId}/html", data);

            // Should handle template errors gracefully - either succeed or return appropriate error
            Assert.True(htmlResponse.StatusCode == HttpStatusCode.OK ||
                       htmlResponse.StatusCode == HttpStatusCode.InternalServerError ||
                       htmlResponse.StatusCode == HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task GenerateHtmlWithEmptyTemplate_Success()
        {
            var request = new ReportRequest
            {
                ReportName = "Empty Template Test",
                Template = ""
            };

            var createResponse = await _client.PostAsJsonAsync("/reports", request);
            createResponse.EnsureSuccessStatusCode();
            var reportId = await createResponse.Content.ReadFromJsonAsync<Guid>();

            var data = new ReportData();
            var htmlResponse = await _client.PostAsJsonAsync($"/reports/{reportId}/html", data);
            htmlResponse.EnsureSuccessStatusCode();

            var html = await htmlResponse.Content.ReadAsStringAsync();
            Assert.Equal("", html);
        }

        [Fact]
        public async Task GenerateHtmlWithNullData_Success()
        {
            var request = new ReportRequest
            {
                ReportName = "Null Data Test",
                Template = "<h1>{{title}}</h1><p>{{content}}</p>"
            };

            var createResponse = await _client.PostAsJsonAsync("/reports", request);
            createResponse.EnsureSuccessStatusCode();
            var reportId = await createResponse.Content.ReadFromJsonAsync<Guid>();

            var data = new ReportData(); // Empty data dictionary
            var htmlResponse = await _client.PostAsJsonAsync($"/reports/{reportId}/html", data);
            htmlResponse.EnsureSuccessStatusCode();

            var html = await htmlResponse.Content.ReadAsStringAsync();
            Assert.Contains("<h1></h1>", html); // Missing variables should render as empty
            Assert.Contains("<p></p>", html);
        }

        [Fact]
        public async Task UploadAssetForNonExistentReport_Returns400OrCreatesPath()
        {
            var nonExistentId = Guid.NewGuid();
            var content = new ByteArrayContent(new byte[] { 1, 2, 3 });
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");

            var response = await _client.PostAsync($"/reports/{nonExistentId}/assets/test.bin", content);

            // Should either return 400/404 for non-existent report or handle gracefully
            Assert.True(response.StatusCode == HttpStatusCode.BadRequest ||
                       response.StatusCode == HttpStatusCode.NotFound ||
                       response.StatusCode == HttpStatusCode.NoContent);
        }

        [Fact]
        public async Task GetAssetForNonExistentReport_Returns400OrNotFound()
        {
            var nonExistentId = Guid.NewGuid();
            var response = await _client.GetAsync($"/reports/{nonExistentId}/assets/test.bin");

            Assert.True(response.StatusCode == HttpStatusCode.BadRequest ||
                       response.StatusCode == HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task ListAssetsForNonExistentReport_HandledGracefully()
        {
            var nonExistentId = Guid.NewGuid();
            var response = await _client.GetAsync($"/reports/{nonExistentId}/assets");

            // Should either return empty array or appropriate error status
            Assert.True(response.StatusCode == HttpStatusCode.OK ||
                       response.StatusCode == HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task InvalidGuidInUrl_Returns400()
        {
            var response = await _client.GetAsync("/reports/invalid-guid");
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task UploadLargeAsset_HandledGracefully()
        {
            var request = new ReportRequest { ReportName = "Large Asset Test", Template = "<h1>Test</h1>" };
            var createResponse = await _client.PostAsJsonAsync("/reports", request);
            createResponse.EnsureSuccessStatusCode();
            var reportId = await createResponse.Content.ReadFromJsonAsync<Guid>();

            // Create a large file (1MB)
            var largeData = new byte[1024 * 1024];
            new Random().NextBytes(largeData);

            var content = new ByteArrayContent(largeData);
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");

            var response = await _client.PostAsync($"/reports/{reportId}/assets/large-file.bin", content);

            // Should either succeed or return appropriate error (e.g., payload too large)
            Assert.True(response.StatusCode == HttpStatusCode.NoContent ||
                       response.StatusCode == HttpStatusCode.RequestEntityTooLarge ||
                       response.StatusCode == HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task ConcurrentReportCreation_HandledGracefully()
        {
            var tasks = new Task<HttpResponseMessage>[10];

            for (int i = 0; i < 10; i++)
            {
                var request = new ReportRequest
                {
                    ReportName = $"Concurrent Report {i}",
                    Template = $"<h1>Report {i}</h1>"
                };
                tasks[i] = _client.PostAsJsonAsync("/reports", request);
            }

            var responses = await Task.WhenAll(tasks);

            foreach (var response in responses)
            {
                Assert.True(response.StatusCode == HttpStatusCode.Created ||
                           response.StatusCode == HttpStatusCode.OK);
            }
        }

        [Fact]
        public async Task SpecialCharactersInReportName_HandledCorrectly()
        {
            var request = new ReportRequest
            {
                ReportName = "Report with special chars: <>\"'&%",
                Template = "<h1>{{title}}</h1>"
            };

            var response = await _client.PostAsJsonAsync("/reports", request);
            Assert.True(response.StatusCode == HttpStatusCode.Created ||
                       response.StatusCode == HttpStatusCode.OK);
        }

        [Fact]
        public async Task EmptyAssetPath_Returns400()
        {
            var request = new ReportRequest { ReportName = "Empty Path Test", Template = "<h1>Test</h1>" };
            var createResponse = await _client.PostAsJsonAsync("/reports", request);
            createResponse.EnsureSuccessStatusCode();
            var reportId = await createResponse.Content.ReadFromJsonAsync<Guid>();

            var content = new ByteArrayContent(new byte[] { 1, 2, 3 });
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");

            var response = await _client.PostAsync($"/reports/{reportId}/assets/", content);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode); // Route not matched
        }

        [Fact]
        public async Task UploadAssetWithoutContentType_HandledGracefully()
        {
            var request = new ReportRequest { ReportName = "No Content Type Test", Template = "<h1>Test</h1>" };
            var createResponse = await _client.PostAsJsonAsync("/reports", request);
            createResponse.EnsureSuccessStatusCode();
            var reportId = await createResponse.Content.ReadFromJsonAsync<Guid>();

            var content = new ByteArrayContent(new byte[] { 1, 2, 3 });
            // Intentionally not setting ContentType header

            var response = await _client.PostAsync($"/reports/{reportId}/assets/no-type.bin", content);

            // Should either succeed with default type or handle gracefully
            Assert.True(response.StatusCode == HttpStatusCode.NoContent ||
                       response.StatusCode == HttpStatusCode.BadRequest);
        }
    }
}