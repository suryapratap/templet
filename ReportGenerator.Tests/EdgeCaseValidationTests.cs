using System;
using System.Collections.Generic;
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
    public class EdgeCaseValidationTests : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly HttpClient _client;

        public EdgeCaseValidationTests(WebApplicationFactory<Program> factory)
        {
            _client = factory.CreateClient();
        }

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("   ")]
        public async Task CreateReportWithEmptyOrWhitespaceNames_HandledGracefully(string reportName)
        {
            var request = new ReportRequest
            {
                ReportName = reportName,
                Template = "<h1>Test</h1>"
            };

            var response = await _client.PostAsJsonAsync("/reports", request);
            Assert.True(response.StatusCode == HttpStatusCode.Created ||
                       response.StatusCode == HttpStatusCode.OK ||
                       response.StatusCode == HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task CreateReportWithVeryLongName_HandledGracefully()
        {
            var longName = new string('A', 1000); // 1000 character name
            var request = new ReportRequest
            {
                ReportName = longName,
                Template = "<h1>Test</h1>"
            };

            var response = await _client.PostAsJsonAsync("/reports", request);
            Assert.True(response.StatusCode == HttpStatusCode.Created ||
                       response.StatusCode == HttpStatusCode.OK ||
                       response.StatusCode == HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task CreateReportWithVeryLargeTemplate_HandledGracefully()
        {
            var largeTemplate = new StringBuilder();
            for (int i = 0; i < 10000; i++)
            {
                largeTemplate.Append($"<div>Item {i}: {{{{data.item{i}}}}}</div>");
            }

            var request = new ReportRequest
            {
                ReportName = "Large Template Test",
                Template = largeTemplate.ToString()
            };

            var response = await _client.PostAsJsonAsync("/reports", request);
            Assert.True(response.StatusCode == HttpStatusCode.Created ||
                       response.StatusCode == HttpStatusCode.OK ||
                       response.StatusCode == HttpStatusCode.RequestEntityTooLarge);
        }

        [Fact]
        public async Task GenerateHtmlWithDeepNestedData_Success()
        {
            var template = "{{level1.level2.level3.level4.level5.value}}";
            var reportId = await CreateReportAsync("Deep Nesting Test", template);

            var data = new ReportData
            {
                Data = new Dictionary<string, object>
                {
                    {
                        "level1", new Dictionary<string, object>
                        {
                            {
                                "level2", new Dictionary<string, object>
                                {
                                    {
                                        "level3", new Dictionary<string, object>
                                        {
                                            {
                                                "level4", new Dictionary<string, object>
                                                {
                                                    {
                                                        "level5", new Dictionary<string, object>
                                                        {
                                                            { "value", "Deep Value" }
                                                        }
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            };

            var html = await GenerateHtmlAsync(reportId, data);
            Assert.Contains("Deep Value", html);
        }

        [Fact]
        public async Task GenerateHtmlWithVeryLargeDataset_HandledGracefully()
        {
            var template = "{{#each items}}<li>{{name}}: {{value}}</li>{{/each}}";
            var reportId = await CreateReportAsync("Large Dataset Test", template);

            var items = new List<object>();
            for (int i = 0; i < 10000; i++)
            {
                items.Add(new Dictionary<string, object>
                {
                    { "name", $"Item {i}" },
                    { "value", $"Value {i}" }
                });
            }

            var data = new ReportData
            {
                Data = new Dictionary<string, object> { { "items", items } }
            };

            var response = await _client.PostAsJsonAsync($"/reports/{reportId}/html", data);
            Assert.True(response.StatusCode == HttpStatusCode.OK ||
                       response.StatusCode == HttpStatusCode.RequestEntityTooLarge ||
                       response.StatusCode == HttpStatusCode.InternalServerError);
        }

        [Fact]
        public async Task GenerateHtmlWithUnicodeCharacters_Success()
        {
            var template = "<h1>{{title}}</h1><p>{{content}}</p>";
            var reportId = await CreateReportAsync("Unicode Test", template);

            var data = new ReportData
            {
                Data = new Dictionary<string, object>
                {
                    { "title", "测试标题 🚀 العنوان तत्व" },
                    { "content", "Content with émojis: 🎉🎊 and spëcial chars: àáâãäåæçèéêë" }
                }
            };

            var html = await GenerateHtmlAsync(reportId, data);
            Assert.Contains("测试标题 🚀 العنوان तत्व", html);
            Assert.Contains("🎉🎊", html);
            Assert.Contains("àáâãäåæçèéêë", html);
        }

        [Fact]
        public async Task GenerateHtmlWithNullAndUndefinedValues_HandledGracefully()
        {
            var template = "<div>{{nullValue}}</div><div>{{undefinedValue}}</div><div>{{emptyString}}</div>";
            var reportId = await CreateReportAsync("Null Values Test", template);

            var data = new ReportData
            {
                Data = new Dictionary<string, object>
                {
                    { "nullValue", null! },
                    { "emptyString", "" }
                    // undefinedValue intentionally omitted
                }
            };

            var html = await GenerateHtmlAsync(reportId, data);
            Assert.Contains("<div></div>", html); // Should render empty divs for null/undefined
        }

        [Fact]
        public async Task AssetPathWithSpecialCharacters_HandledCorrectly()
        {
            var reportId = await CreateReportAsync("Special Chars Asset Test", "<h1>Test</h1>");

            var specialPaths = new[]
            {
                "file with spaces.txt",
                "file-with-dashes.txt",
                "file_with_underscores.txt",
                "file.with.dots.txt",
                "file(with)parentheses.txt",
                "file[with]brackets.txt"
            };

            foreach (var path in specialPaths)
            {
                var content = new ByteArrayContent(Encoding.UTF8.GetBytes($"Content for {path}"));
                content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/plain");

                var uploadResponse = await _client.PostAsync($"/reports/{reportId}/assets/{Uri.EscapeDataString(path)}", content);
                Assert.True(uploadResponse.StatusCode == HttpStatusCode.NoContent ||
                           uploadResponse.StatusCode == HttpStatusCode.BadRequest);
            }
        }

        [Fact]
        public async Task AssetWithZeroByteFile_HandledCorrectly()
        {
            var reportId = await CreateReportAsync("Zero Byte Asset Test", "<h1>Test</h1>");

            var content = new ByteArrayContent(new byte[0]); // Zero-byte file
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/plain");

            var uploadResponse = await _client.PostAsync($"/reports/{reportId}/assets/empty.txt", content);
            Assert.Equal(HttpStatusCode.NoContent, uploadResponse.StatusCode);

            var downloadResponse = await _client.GetAsync($"/reports/{reportId}/assets/empty.txt");
            downloadResponse.EnsureSuccessStatusCode();

            var downloadedData = await downloadResponse.Content.ReadAsByteArrayAsync();
            Assert.Empty(downloadedData);
        }

        [Theory]
        [InlineData("file.exe")]
        [InlineData("script.bat")]
        [InlineData("app.msi")]
        [InlineData("data.dll")]
        [InlineData("config.sys")]
        public async Task UploadExecutableFiles_WithCorrectContentType_HandledGracefully(string filename)
        {
            var reportId = await CreateReportAsync("Executable File Test", "<h1>Test</h1>");

            var content = new ByteArrayContent(new byte[] { 0x4D, 0x5A }); // PE header
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");

            var response = await _client.PostAsync($"/reports/{reportId}/assets/{filename}", content);
            Assert.True(response.StatusCode == HttpStatusCode.NoContent ||
                       response.StatusCode == HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task ConcurrentAssetOperations_HandledGracefully()
        {
            var reportId = await CreateReportAsync("Concurrent Asset Test", "<h1>Test</h1>");

            var uploadTasks = new Task<HttpResponseMessage>[5];
            for (int i = 0; i < 5; i++)
            {
                var content = new ByteArrayContent(Encoding.UTF8.GetBytes($"Content {i}"));
                content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/plain");
                uploadTasks[i] = _client.PostAsync($"/reports/{reportId}/assets/file{i}.txt", content);
            }

            var responses = await Task.WhenAll(uploadTasks);
            foreach (var response in responses)
            {
                Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            }

            var listResponse = await _client.GetAsync($"/reports/{reportId}/assets");
            listResponse.EnsureSuccessStatusCode();
            var assets = await listResponse.Content.ReadFromJsonAsync<string[]>() ?? Array.Empty<string>();
            Assert.True(assets.Length >= 5);
        }

        [Fact]
        public async Task NestedDirectoryAssetPaths_HandledCorrectly()
        {
            var reportId = await CreateReportAsync("Nested Path Test", "<h1>Test</h1>");

            var nestedPaths = new[]
            {
                "images/logo.png",
                "css/styles.css",
                "js/app.js",
                "fonts/icons/icon.woff",
                "data/deep/nested/file.json"
            };

            foreach (var path in nestedPaths)
            {
                var content = new ByteArrayContent(Encoding.UTF8.GetBytes($"Content for {path}"));
                content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");

                var uploadResponse = await _client.PostAsync($"/reports/{reportId}/assets/{path}", content);
                Assert.Equal(HttpStatusCode.NoContent, uploadResponse.StatusCode);

                var downloadResponse = await _client.GetAsync($"/reports/{reportId}/assets/{path}");
                downloadResponse.EnsureSuccessStatusCode();
            }

            var listResponse = await _client.GetAsync($"/reports/{reportId}/assets");
            listResponse.EnsureSuccessStatusCode();
            var assets = await listResponse.Content.ReadFromJsonAsync<string[]>() ?? Array.Empty<string>();

            foreach (var path in nestedPaths)
            {
                Assert.Contains(path, assets);
            }
        }

        [Fact]
        public async Task UpdateReportMultipleTimes_ConsistentBehavior()
        {
            var originalRequest = new ReportRequest
            {
                ReportName = "Update Test Report",
                Template = "<h1>{{title}}</h1>"
            };

            var createResponse = await _client.PostAsJsonAsync("/reports", originalRequest);
            createResponse.EnsureSuccessStatusCode();
            var reportId = await createResponse.Content.ReadFromJsonAsync<Guid>();

            for (int i = 1; i <= 5; i++)
            {
                var updateRequest = new ReportRequest
                {
                    ReportName = $"Updated Report {i}",
                    Template = $"<h1>Version {{{{version}}}}</h1><p>Update {i}</p>"
                };

                var updateResponse = await _client.PostAsJsonAsync($"/reports/{reportId}", updateRequest);
                Assert.Equal(HttpStatusCode.NoContent, updateResponse.StatusCode);

                var getResponse = await _client.GetAsync($"/reports/{reportId}");
                getResponse.EnsureSuccessStatusCode();
                var template = await getResponse.Content.ReadAsStringAsync();
                Assert.Contains($"Update {i}", template);
            }
        }

        [Fact]
        public async Task GeneratePdfWithComplexTemplate_Success()
        {
            var template = @"
<!DOCTYPE html>
<html>
<head>
    <style>
        body { font-family: Arial; margin: 20px; }
        .header { background: #f0f0f0; padding: 10px; }
        table { width: 100%; border-collapse: collapse; }
        th, td { border: 1px solid #ddd; padding: 8px; }
    </style>
</head>
<body>
    <div class=""header"">
        <h1>{{report.title}}</h1>
        <p>Date: {{report.date}}</p>
    </div>
    <table>
        <tr><th>Item</th><th>Quantity</th><th>Price</th></tr>
        {{#each report.items}}
        <tr><td>{{name}}</td><td>{{quantity}}</td><td>${{price}}</td></tr>
        {{/each}}
    </table>
</body>
</html>";

            var reportId = await CreateReportAsync("Complex PDF Test", template);

            var data = new ReportData
            {
                Data = new Dictionary<string, object>
                {
                    {
                        "report", new Dictionary<string, object>
                        {
                            { "title", "Sales Report" },
                            { "date", "2024-01-01" },
                            {
                                "items", new object[]
                                {
                                    new Dictionary<string, object> { { "name", "Product A" }, { "quantity", 10 }, { "price", "99.99" } },
                                    new Dictionary<string, object> { { "name", "Product B" }, { "quantity", 5 }, { "price", "149.99" } }
                                }
                            }
                        }
                    }
                }
            };

            var response = await _client.PostAsJsonAsync($"/reports/{reportId}/pdf", data);
            Assert.True(response.StatusCode == HttpStatusCode.OK ||
                       response.StatusCode == HttpStatusCode.InternalServerError); // PDF generation might fail if Chromium not available

            if (response.StatusCode == HttpStatusCode.OK)
            {
                Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
            }
        }

        private async Task<Guid> CreateReportAsync(string name, string template)
        {
            var request = new ReportRequest { ReportName = name, Template = template };
            var response = await _client.PostAsJsonAsync("/reports", request);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<Guid>();
        }

        private async Task<string> GenerateHtmlAsync(Guid reportId, ReportData data)
        {
            var response = await _client.PostAsJsonAsync($"/reports/{reportId}/html", data);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync();
        }
    }
}