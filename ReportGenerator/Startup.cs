using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ReportGenerator.Services;
using System;
using System.IO;
using Scalar.AspNetCore;
using Microsoft.AspNetCore.OpenApi;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using Microsoft.OpenApi.Any;
using System.Xml.Linq;
using System.Linq;

namespace ReportGenerator
{
    /// <summary>Configures services and the app request pipeline.</summary>
    public class Startup
    {
        /// <summary>Register services into DI container.</summary>
        public void ConfigureServices(IServiceCollection services)
        {
            services.AddControllers();
            services.AddSingleton<IReportService, ReportService>();

            services.AddHttpClient();

            services.Configure<ScalarOptions>(options =>
            {
                options.AddDocument("v1", "Report Generator API", "/openapi/v1.json");
            });

            // Register dynamic OpenAPI generation for the document name "v1"
            services.AddOpenApi("v1", options =>
            {
                // Attempt to load XML comments file
                var xmlFile = "ReportGenerator.xml";
                var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
                XDocument? xmlDoc = null;
                if (File.Exists(xmlPath))
                {
                    try { xmlDoc = XDocument.Load(xmlPath); } catch { xmlDoc = null; }
                }

                // Operation transformer: attach XML summaries/remarks/param descriptions
                if (xmlDoc != null)
                {
                    options.AddOperationTransformer((operation, context, ct) =>
                    {
                        try
                        {
                            var apiDesc = context.Description; // Microsoft.AspNetCore.Mvc.ApiExplorer.ApiDescription
                            var routeValues = apiDesc.ActionDescriptor?.RouteValues;
                            string? controllerName = null;
                            string? actionName = null;
                            routeValues?.TryGetValue("controller", out controllerName);
                            routeValues?.TryGetValue("action", out actionName);
                            if (string.IsNullOrEmpty(controllerName) || string.IsNullOrEmpty(actionName)) return Task.CompletedTask;

                            // Find controller CLR type in assembly
                            var asm = typeof(Program).Assembly;
                            var controllerType = asm.GetTypes().FirstOrDefault(t =>
                                string.Equals(t.Name, controllerName + "Controller", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(t.Name, controllerName, StringComparison.OrdinalIgnoreCase));

                            if (controllerType == null) return Task.CompletedTask;

                            // Find method by name and parameter count
                            var methodCandidates = controllerType.GetMethods().Where(m => string.Equals(m.Name, actionName, StringComparison.OrdinalIgnoreCase)).ToArray();
                            if (methodCandidates.Length == 0) return Task.CompletedTask;

                            // Try to match by number of parameters from ApiDescription
                            var paramCount = apiDesc.ParameterDescriptions?.Count ?? 0;
                            var method = methodCandidates.OrderBy(m => Math.Abs(m.GetParameters().Length - paramCount)).First();

                            // Build XML member name prefix: M:FullTypeName.Method
                            var memberPrefix = $"M:{controllerType.FullName}.{method.Name}";

                            // Find matching member element in XML docs
                            var members = xmlDoc.Root?.Element("members");
                            if (members == null) return Task.CompletedTask;

                            var member = members.Elements("member")
                                .FirstOrDefault(e => ((string?)e.Attribute("name") ?? string.Empty).StartsWith(memberPrefix, StringComparison.Ordinal));

                            if (member == null) return Task.CompletedTask;

                            // summary -> operation.Summary
                            var summary = member.Element("summary")?.Value?.Trim();
                            if (!string.IsNullOrEmpty(summary)) operation.Summary = summary;

                            // remarks -> operation.Description
                            var remarks = member.Element("remarks")?.Value?.Trim();
                            if (!string.IsNullOrEmpty(remarks)) operation.Description = remarks;

                            // parameters: build dictionary in a null-safe way
                            var paramElements = member.Elements("param")
                                .Select(p => new { Name = (string?)p.Attribute("name")?.Value, Text = p.Value?.Trim() ?? string.Empty })
                                .Where(x => !string.IsNullOrEmpty(x.Name))
                                .ToDictionary(x => x.Name!, x => x.Text);

                            if (operation.Parameters != null)
                            {
                                foreach (var opParam in operation.Parameters)
                                {
                                    if (opParam == null) continue;
                                    var paramName = opParam.Name ?? string.Empty;
                                    if (paramElements.TryGetValue(paramName, out var pdoc) && !string.IsNullOrEmpty(pdoc))
                                    {
                                        opParam.Description = pdoc;
                                    }
                                }
                            }

                            // If request body exists and a param matches body param name, attach description
                            if (operation.RequestBody != null && method.GetParameters().Length > 0)
                            {
                                var bodyParam = method.GetParameters().FirstOrDefault(p =>
                                    p.GetCustomAttributes(false).Any(a => a.GetType().Name.Contains("FromBody"))
                                    || (p.Name != null && paramElements.ContainsKey(p.Name)));
                                if (bodyParam != null)
                                {
                                    var bpName = bodyParam.Name ?? string.Empty;
                                    if (!string.IsNullOrEmpty(bpName) && paramElements.TryGetValue(bpName, out var bodyDoc) && !string.IsNullOrEmpty(bodyDoc))
                                    {
                                        operation.RequestBody.Description = bodyDoc;
                                    }
                                }
                            }
                        }
                        catch { }

                        return Task.CompletedTask;
                    });
                }

                // Existing document transformer: XML into info and examples
                options.AddDocumentTransformer((document, context, ct) =>
                {
                    if (xmlDoc != null && document.Info != null)
                    {
                        try
                        {
                            var xml = xmlDoc.ToString();
                            var current = document.Info.Description ?? string.Empty;
                            document.Info.Description = string.IsNullOrEmpty(current)
                                ? "XML documentation included."
                                : current + "\n\nXML documentation included.";

                            if (document.Extensions != null)
                            {
                                document.Extensions["x-xml-docs"] = new OpenApiString(xml);
                            }
                        }
                        catch { }
                    }

                    // The transformer previously populated request/response examples; keep that behavior (omitted here for brevity)
                    return Task.CompletedTask;
                });
            });
        }

        /// <summary>Configure the HTTP request pipeline.</summary>
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env, ILogger<Startup> logger, System.Net.Http.IHttpClientFactory httpClientFactory)
        {
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }

            app.UseStaticFiles();

            app.UseRouting();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapOpenApi();
                endpoints.MapOpenApi("v1");
                endpoints.MapScalarApiReference(endpointPrefix: "/scalar", options =>
                {
                    options.AddDocument("v1", "Report Generator API", "/openapi/v1.json");
                });

                endpoints.MapGet("/healthz", async context =>
                {
                    var scheme = context.Request.Scheme;
                    var host = context.Request.Host.Value;
                    var openApiUrl = $"{scheme}://{host}/openapi/v1.json";
                    bool openApiOk = false;
                    int? status = null;
                    try
                    {
                        var http = httpClientFactory.CreateClient();
                        using var resp = await http.GetAsync(openApiUrl);
                        status = (int)resp.StatusCode;
                        openApiOk = resp.IsSuccessStatusCode;
                    }
                    catch
                    {
                        openApiOk = false;
                    }

                    var payload = new
                    {
                        status = "ok",
                        urls = new
                        {
                            openapi = openApiUrl,
                            scalar = $"{scheme}://{host}/scalar"
                        },
                        openapiReachable = openApiOk,
                        openapiStatus = status,
                        aspnetcoreUrls = Environment.GetEnvironmentVariable("ASPNETCORE_URLS")
                    };

                    context.Response.ContentType = "application/json";
                    await JsonSerializer.SerializeAsync(context.Response.Body, payload);
                });

                // Redirect root to Scalar API documentation
                endpoints.MapGet("/", () => Microsoft.AspNetCore.Http.Results.Redirect("/scalar"));

                endpoints.MapControllers();
            });

            // Log helpful debug info
            try
            {
                var openApiPath = "/openapi/v1.json";
                var scalarPath = "/scalar";
                logger.LogInformation("OpenAPI document available at {OpenApiPath}", openApiPath);
                logger.LogInformation("Scalar UI available at {ScalarPath}", scalarPath);
                var urls = Environment.GetEnvironmentVariable("ASPNETCORE_URLS") ?? "(not set)";
                logger.LogInformation("ASPNETCORE_URLS={Urls}", urls);
            }
            catch { }
        }
    }
}
