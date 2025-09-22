using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;
using ReportGenerator.Models;

namespace ReportGenerator.Tests
{
    public class HandlebarsTemplateBindingTests : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly HttpClient _client;

        public HandlebarsTemplateBindingTests(WebApplicationFactory<Program> factory)
        {
            _client = factory.CreateClient();
        }

        [Fact]
        public async Task SimpleVariableBinding_Success()
        {
            var template = "<h1>{{title}}</h1><p>{{message}}</p>";
            var reportId = await CreateReportAsync("Simple Variable Test", template);

            var data = new ReportData
            {
                Data = new Dictionary<string, object>
                {
                    { "title", "Test Title" },
                    { "message", "Test Message" }
                }
            };

            var html = await GenerateHtmlAsync(reportId, data);

            Assert.Contains("<h1>Test Title</h1>", html);
            Assert.Contains("<p>Test Message</p>", html);
        }

        [Fact]
        public async Task ArrayIteration_Success()
        {
            var template = "<ul>{{#each items}}<li>{{this}}</li>{{/each}}</ul>";
            var reportId = await CreateReportAsync("Array Test", template);

            var data = new ReportData
            {
                Data = new Dictionary<string, object>
                {
                    { "items", new[] { "Item 1", "Item 2", "Item 3" } }
                }
            };

            var html = await GenerateHtmlAsync(reportId, data);

            Assert.Contains("<ul>", html);
            Assert.Contains("<li>Item 1</li>", html);
            Assert.Contains("<li>Item 2</li>", html);
            Assert.Contains("<li>Item 3</li>", html);
            Assert.Contains("</ul>", html);
        }

        [Fact]
        public async Task ObjectPropertyBinding_Success()
        {
            var template = "<div><h2>{{user.name}}</h2><p>Email: {{user.email}}</p><p>Age: {{user.age}}</p></div>";
            var reportId = await CreateReportAsync("Object Property Test", template);

            var data = new ReportData
            {
                Data = new Dictionary<string, object>
                {
                    { "user", new Dictionary<string, object>
                        {
                            { "name", "John Doe" },
                            { "email", "john@example.com" },
                            { "age", 30 }
                        }
                    }
                }
            };

            var html = await GenerateHtmlAsync(reportId, data);

            Assert.Contains("<h2>John Doe</h2>", html);
            Assert.Contains("Email: john@example.com", html);
            Assert.Contains("Age: 30", html);
        }

        [Fact]
        public async Task ConditionalRendering_WithIfHelper_Success()
        {
            var template = "{{#if showTitle}}<h1>{{title}}</h1>{{/if}}{{#unless hideContent}}<p>{{content}}</p>{{/unless}}";
            var reportId = await CreateReportAsync("Conditional Test", template);

            var data = new ReportData
            {
                Data = new Dictionary<string, object>
                {
                    { "showTitle", true },
                    { "hideContent", false },
                    { "title", "Conditional Title" },
                    { "content", "This content should show" }
                }
            };

            var html = await GenerateHtmlAsync(reportId, data);

            Assert.Contains("<h1>Conditional Title</h1>", html);
            Assert.Contains("<p>This content should show</p>", html);
        }

        [Fact]
        public async Task ConditionalRendering_WhenConditionFalse_HidesContent()
        {
            var template = "{{#if showTitle}}<h1>{{title}}</h1>{{/if}}{{#unless hideContent}}<p>{{content}}</p>{{/unless}}";
            var reportId = await CreateReportAsync("Conditional False Test", template);

            var data = new ReportData
            {
                Data = new Dictionary<string, object>
                {
                    { "showTitle", false },
                    { "hideContent", true },
                    { "title", "Hidden Title" },
                    { "content", "Hidden content" }
                }
            };

            var html = await GenerateHtmlAsync(reportId, data);

            Assert.DoesNotContain("Hidden Title", html);
            Assert.DoesNotContain("Hidden content", html);
        }

        [Fact]
        public async Task NestedArraysAndObjects_Success()
        {
            var template = @"
<div>
    <h1>{{companyName}}</h1>
    {{#each departments}}
    <div class=""department"">
        <h2>{{name}}</h2>
        <ul>
        {{#each employees}}
            <li>{{name}} - {{position}} ({{salary}})</li>
        {{/each}}
        </ul>
    </div>
    {{/each}}
</div>";

            var reportId = await CreateReportAsync("Nested Data Test", template);

            var data = new ReportData
            {
                Data = new Dictionary<string, object>
                {
                    { "companyName", "Tech Corp" },
                    { "departments", new object[]
                        {
                            new Dictionary<string, object>
                            {
                                { "name", "Engineering" },
                                { "employees", new object[]
                                    {
                                        new Dictionary<string, object> { { "name", "Alice" }, { "position", "Developer" }, { "salary", "$90k" } },
                                        new Dictionary<string, object> { { "name", "Bob" }, { "position", "Senior Developer" }, { "salary", "$120k" } }
                                    }
                                }
                            },
                            new Dictionary<string, object>
                            {
                                { "name", "Marketing" },
                                { "employees", new object[]
                                    {
                                        new Dictionary<string, object> { { "name", "Carol" }, { "position", "Manager" }, { "salary", "$100k" } }
                                    }
                                }
                            }
                        }
                    }
                }
            };

            var html = await GenerateHtmlAsync(reportId, data);

            Assert.Contains("<h1>Tech Corp</h1>", html);
            Assert.Contains("<h2>Engineering</h2>", html);
            Assert.Contains("<h2>Marketing</h2>", html);
            Assert.Contains("Alice - Developer ($90k)", html);
            Assert.Contains("Bob - Senior Developer ($120k)", html);
            Assert.Contains("Carol - Manager ($100k)", html);
        }

        [Fact]
        public async Task EmptyArrayHandling_Success()
        {
            var template = "{{#each items}}<li>{{this}}</li>{{else}}<p>No items found</p>{{/each}}";
            var reportId = await CreateReportAsync("Empty Array Test", template);

            var data = new ReportData
            {
                Data = new Dictionary<string, object>
                {
                    { "items", new string[0] }
                }
            };

            var html = await GenerateHtmlAsync(reportId, data);

            Assert.Contains("<p>No items found</p>", html);
            Assert.DoesNotContain("<li>", html);
        }

        [Fact]
        public async Task MissingVariableHandling_RendersEmpty()
        {
            var template = "<h1>{{title}}</h1><p>{{missingVariable}}</p><p>{{description}}</p>";
            var reportId = await CreateReportAsync("Missing Variable Test", template);

            var data = new ReportData
            {
                Data = new Dictionary<string, object>
                {
                    { "title", "Present Title" },
                    { "description", "Present Description" }
                    // missingVariable intentionally omitted
                }
            };

            var html = await GenerateHtmlAsync(reportId, data);

            Assert.Contains("<h1>Present Title</h1>", html);
            Assert.Contains("<p>Present Description</p>", html);
            // Missing variable should render as empty
            Assert.Contains("<p></p>", html);
        }

        [Fact]
        public async Task SpecialCharactersAndHtmlEscaping_Success()
        {
            var template = "<p>{{message}}</p><div>{{{rawHtml}}}</div>";
            var reportId = await CreateReportAsync("Special Characters Test", template);

            var data = new ReportData
            {
                Data = new Dictionary<string, object>
                {
                    { "message", "Text with <script>alert('xss')</script> & special chars" },
                    { "rawHtml", "<strong>Bold text</strong>" }
                }
            };

            var html = await GenerateHtmlAsync(reportId, data);

            // Regular {{}} should escape HTML
            Assert.Contains("&lt;script&gt;", html);
            Assert.Contains("&amp; special chars", html);

            // Triple {{{ }}} should not escape HTML
            Assert.Contains("<strong>Bold text</strong>", html);
        }

        [Fact]
        public async Task NumericAndBooleanValues_Success()
        {
            var template = @"
<div>
    <p>Count: {{count}}</p>
    <p>Price: ${{price}}</p>
    <p>Is Available: {{isAvailable}}</p>
    {{#if isAvailable}}
        <p>In Stock!</p>
    {{else}}
        <p>Out of Stock</p>
    {{/if}}
</div>";

            var reportId = await CreateReportAsync("Data Types Test", template);

            var data = new ReportData
            {
                Data = new Dictionary<string, object>
                {
                    { "count", 42 },
                    { "price", 29.99 },
                    { "isAvailable", true }
                }
            };

            var html = await GenerateHtmlAsync(reportId, data);

            Assert.Contains("Count: 42", html);
            Assert.Contains("Price: $29.99", html);
            Assert.Contains("Is Available: True", html);
            Assert.Contains("<p>In Stock!</p>", html);
        }

        [Fact]
        public async Task ComplexReport_FullExample_Success()
        {
            var template = @"
<!DOCTYPE html>
<html>
<head>
    <title>{{report.title}}</title>
    <style>
        body { font-family: Arial, sans-serif; }
        .header { background: #f0f0f0; padding: 20px; }
        .section { margin: 20px 0; }
        table { border-collapse: collapse; width: 100%; }
        th, td { border: 1px solid #ddd; padding: 8px; text-align: left; }
        th { background-color: #f2f2f2; }
    </style>
</head>
<body>
    <div class=""header"">
        <h1>{{report.title}}</h1>
        <p>Generated on: {{report.date}}</p>
        <p>Total Records: {{report.totalRecords}}</p>
    </div>

    <div class=""section"">
        <h2>Summary</h2>
        <p>{{report.summary}}</p>
    </div>

    <div class=""section"">
        <h2>Data</h2>
        <table>
            <thead>
                <tr>
                    {{#each report.columns}}
                    <th>{{this}}</th>
                    {{/each}}
                </tr>
            </thead>
            <tbody>
                {{#each report.rows}}
                <tr>
                    {{#each this}}
                    <td>{{this}}</td>
                    {{/each}}
                </tr>
                {{/each}}
            </tbody>
        </table>
    </div>

    {{#if report.showFooter}}
    <div class=""section"">
        <h3>Notes</h3>
        <ul>
        {{#each report.notes}}
            <li>{{this}}</li>
        {{/each}}
        </ul>
    </div>
    {{/if}}
</body>
</html>";

            var reportId = await CreateReportAsync("Complex Report Test", template);

            var data = new ReportData
            {
                Data = new Dictionary<string, object>
                {
                    { "report", new Dictionary<string, object>
                        {
                            { "title", "Sales Report Q4 2024" },
                            { "date", "2024-12-31" },
                            { "totalRecords", 150 },
                            { "summary", "This report shows strong performance in Q4 with 25% growth." },
                            { "columns", new[] { "Product", "Sales", "Revenue" } },
                            { "rows", new object[]
                                {
                                    new[] { "Product A", "120", "$12,000" },
                                    new[] { "Product B", "85", "$8,500" },
                                    new[] { "Product C", "203", "$20,300" }
                                }
                            },
                            { "showFooter", true },
                            { "notes", new[] { "All figures are preliminary", "Final audit pending", "Contact finance for details" } }
                        }
                    }
                }
            };

            var html = await GenerateHtmlAsync(reportId, data);

            Assert.Contains("Sales Report Q4 2024", html);
            Assert.Contains("Generated on: 2024-12-31", html);
            Assert.Contains("Total Records: 150", html);
            Assert.Contains("25% growth", html);
            Assert.Contains("<th>Product</th>", html);
            Assert.Contains("<th>Sales</th>", html);
            Assert.Contains("<th>Revenue</th>", html);
            Assert.Contains("Product A", html);
            Assert.Contains("$12,000", html);
            Assert.Contains("All figures are preliminary", html);
            Assert.Contains("<!DOCTYPE html>", html);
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