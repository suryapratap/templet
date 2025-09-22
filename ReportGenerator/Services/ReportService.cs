using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using HandlebarsDotNet;
using Microsoft.AspNetCore.Mvc;
using PuppeteerSharp;
using ReportGenerator.Models;

namespace ReportGenerator.Services
{
    /// <summary>
    /// In-memory implementation of <see cref="IReportService"/> used for report management and rendering.
    ///
    /// Notes:
    /// - The application uses <c>PuppeteerSharp</c> to render PDFs. The library version is centralized in
    ///   <c>Directory.Build.props</c> via the <c>PuppeteerSharpVersion</c> MSBuild property so the
    ///   application and the build-time Chromium downloader stay in sync.
    /// - At runtime the service prefers an environment-provided Chromium executable via the
    ///   <c>CHROME_PATH</c> environment variable; if not set the service uses PuppeteerSharp's
    ///   BrowserFetcher to download Chromium into a local <c>chrome/</c> folder on first use.
    /// </summary>
    public class ReportService : IReportService
    {
        /// <summary>Filesystem-backed report store and operations.</summary>
        /// <remarks>
        /// Storage layout (under appstorage, configurable via APP_STORAGE_PATH):
        /// appstorage/
        ///   report_index.txt
        ///   assets/                  (common shared assets)
        ///   reports/{reportId}/
        ///     .report_name
        ///     .template
        ///     assets/{path/to/file}
        /// </remarks>
        // Static/shared Chrome executable path (nullable)
        private static string? _chromeExecutablePath;
        // Lock to serialize chromium download across threads/processes in tests
        private static readonly object _chromeDownloadLock = new();
        // Lock to serialize writes to the report index file to avoid concurrent writer IO exceptions in tests
        private static readonly object _reportIndexLock = new();

        /// <summary>Sets the chrome executable path used for PuppeteerSharp.</summary>
        /// <param name="path">Path to the chrome executable.</param>
        public static void SetChromeExecutablePath(string path)
        {
            _chromeExecutablePath = path;
        }

        private string GetAppStorageRoot()
        {
            var env = Environment.GetEnvironmentVariable("APP_STORAGE_PATH");
            if (!string.IsNullOrEmpty(env)) return env;
            return Path.Combine(Directory.GetCurrentDirectory(), "appstorage");
        }

        private string GetReportsRoot() => Path.Combine(GetAppStorageRoot(), "reports");

        private string GetSharedAssetsRoot() => Path.Combine(GetAppStorageRoot(), "assets");

        private string GetReportFolder(Guid reportId) => Path.Combine(GetReportsRoot(), reportId.ToString());

        private string GetReportNameFile(Guid reportId) => Path.Combine(GetReportFolder(reportId), ".report_name");

        private string GetReportTemplateFile(Guid reportId) => Path.Combine(GetReportFolder(reportId), ".template");

        private string GetReportIndexFile() => Path.Combine(GetAppStorageRoot(), "report_index.txt");

        /// <summary>Returns report summaries.</summary>
        public ServiceResult<object[]> GetReports()
        {
            var index = GetReportIndexFile();
            var list = new List<object>();
            if (!File.Exists(index)) return ServiceResult<object[]>.Ok(list.ToArray());
            foreach (var line in File.ReadAllLines(index))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var parts = line.Split('\t');
                if (parts.Length >= 2 && Guid.TryParse(parts[0], out var id))
                {
                    list.Add(new { report_id = id, report_name = parts[1] });
                }
            }
            return ServiceResult<object[]>.Ok(list.ToArray());
        }

        /// <summary>Creates a new report and returns its ID.</summary>
        public ServiceResult<Guid> CreateReport(ReportRequest request)
        {
            var reportId = Guid.NewGuid();
            var folder = GetReportFolder(reportId);
            Directory.CreateDirectory(folder);
            // write name and template
            File.WriteAllText(GetReportNameFile(reportId), request.ReportName ?? string.Empty);
            File.WriteAllText(GetReportTemplateFile(reportId), request.Template ?? string.Empty);
            // create assets folder
            Directory.CreateDirectory(Path.Combine(folder, "assets"));
            // ensure appstorage and index
            Directory.CreateDirectory(GetAppStorageRoot());
            var indexFile = GetReportIndexFile();
            lock (_reportIndexLock)
            {
                // Use append in a lock to avoid concurrent write collisions in tests/environments where multiple threads
                // may create reports at the same time.
                File.AppendAllLines(indexFile, new[] { $"{reportId}\t{(request.ReportName ?? string.Empty)}" });
            }
            return ServiceResult<Guid>.Created(reportId);
        }

        /// <summary>Returns template for a report.</summary>
        public ServiceResult<string> GetReport(Guid reportId)
        {
            var tplFile = GetReportTemplateFile(reportId);
            if (!File.Exists(tplFile)) return ServiceResult<string>.NotFound();
            var tpl = File.ReadAllText(tplFile);
            return ServiceResult<string>.Ok(tpl);
        }

        /// <summary>Applies provided data to the report template and returns HTML.</summary>
        public ServiceResult<string> GenerateHtml(Guid reportId, ReportData data)
        {
            var tplFile = GetReportTemplateFile(reportId);
            if (!File.Exists(tplFile)) return ServiceResult<string>.NotFound();
            var tplText = File.ReadAllText(tplFile);
            var template = Handlebars.Compile(tplText);
            var html = template(data);
            return ServiceResult<string>.Ok(html);
        }

        /// <summary>Updates a report's name and template.</summary>
        public ServiceResult<object> UpdateReport(Guid reportId, ReportRequest request)
        {
            var folder = GetReportFolder(reportId);
            if (!Directory.Exists(folder)) return ServiceResult<object>.NotFound();
            File.WriteAllText(GetReportNameFile(reportId), request.ReportName ?? string.Empty);
            File.WriteAllText(GetReportTemplateFile(reportId), request.Template ?? string.Empty);
            // update index
            var indexFile = GetReportIndexFile();
            lock (_reportIndexLock)
            {
                var lines = new List<string>();
                bool found = false;

                if (File.Exists(indexFile))
                {
                    lines.AddRange(File.ReadAllLines(indexFile));
                    for (int i = 0; i < lines.Count; i++)
                    {
                        var parts = lines[i].Split('\t');
                        if (parts.Length >= 1 && parts[0].Equals(reportId.ToString(), StringComparison.OrdinalIgnoreCase))
                        {
                            lines[i] = $"{reportId}\t{(request.ReportName ?? string.Empty)}";
                            found = true;
                            break;
                        }
                    }
                }

                // If report wasn't found in index, add it
                if (!found)
                {
                    Directory.CreateDirectory(GetAppStorageRoot());
                    lines.Add($"{reportId}\t{(request.ReportName ?? string.Empty)}");
                }

                File.WriteAllLines(indexFile, lines);
            }
            return ServiceResult<object>.NoContent();
        }

        // Asset management implementation
        private string GetAssetsFolder(Guid reportId)
        {
            return Path.Combine(GetReportFolder(reportId), "assets");
        }

        private static bool TryResolveSafePath(string root, string assetPath, out string fullPath)
        {
            fullPath = string.Empty;
            if (assetPath == null) return false;
            var decoded = Uri.UnescapeDataString(assetPath);
            if (decoded.Contains("..") || decoded.Contains("../") || decoded.Contains("..\\") || decoded.StartsWith("/") || decoded.StartsWith("\\"))
            {
                return false;
            }
            assetPath = assetPath.Replace('\\', '/').TrimStart('/');
            var combined = Path.Combine(root, assetPath.Replace('/', Path.DirectorySeparatorChar));
            var full = Path.GetFullPath(combined);
            var rootFull = Path.GetFullPath(root);
            if (!rootFull.EndsWith(Path.DirectorySeparatorChar)) rootFull += Path.DirectorySeparatorChar;
            if (!full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
            {
                fullPath = string.Empty;
                return false;
            }
            fullPath = full;
            return true;
        }

        private static string GetContentTypeForFile(string path)
        {
            var provider = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
            if (provider.TryGetContentType(path, out var contentType)) return contentType;
            return "application/octet-stream";
        }

        /// <summary>Lists asset file paths for the report.</summary>
        public ServiceResult<string[]> ListAssets(Guid reportId)
        {
            var reportDir = GetAssetsFolder(reportId);
            if (!Directory.Exists(reportDir)) return ServiceResult<string[]>.Ok(Array.Empty<string>());
            var files = Directory.GetFiles(reportDir, "*", SearchOption.AllDirectories);
            var relative = new List<string>();
            foreach (var f in files) relative.Add(Path.GetRelativePath(reportDir, f).Replace("\\", "/"));
            return ServiceResult<string[]>.Ok(relative.ToArray());
        }

        /// <summary>Gets a report asset as a file stream result.</summary>
        public Task<ServiceResult<FilePayload>> GetAsset(Guid reportId, string assetPath)
        {
            var reportDir = GetAssetsFolder(reportId);
            if (!TryResolveSafePath(reportDir, assetPath, out var fullPath)) return Task.FromResult(ServiceResult<FilePayload>.BadRequest("Invalid asset path."));
            if (!File.Exists(fullPath)) return Task.FromResult(ServiceResult<FilePayload>.NotFound());
            var stream = File.OpenRead(fullPath);
            var contentType = GetContentTypeForFile(fullPath);
            var payload = new FilePayload { Stream = stream, ContentType = contentType, FileName = Path.GetFileName(fullPath) };
            return Task.FromResult(ServiceResult<FilePayload>.Ok(payload));
        }

        /// <summary>Uploads an asset and stores it under the report assets folder.</summary>
        public async Task<ServiceResult<object>> UploadAsset(Guid reportId, string assetPath, string? contentType, Stream content)
        {
            var reportDir = GetAssetsFolder(reportId);
            // Resolve and validate the requested path first to prevent traversal-based directory creation
            if (!TryResolveSafePath(reportDir, assetPath, out var fullPath)) return ServiceResult<object>.BadRequest("Invalid asset path.");
            var allowed = new[] { "image/png", "image/jpeg", "image/gif", "text/css", "application/javascript", "application/octet-stream", "text/plain" };
            if (contentType != null && !allowed.Contains(contentType, StringComparer.OrdinalIgnoreCase))
            {
                return ServiceResult<object>.BadRequest("Content-Type not allowed for uploads.");
            }
            var dir = Path.GetDirectoryName(fullPath);
            if (string.IsNullOrEmpty(dir)) dir = reportDir;
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            using var fs = File.Create(fullPath);
            await content.CopyToAsync(fs);
            return ServiceResult<object>.NoContent();
        }

        /// <summary>Generates a PDF by rendering the report HTML and using PuppeteerSharp.</summary>
        public async Task<ServiceResult<FilePayload>> GeneratePdf(Guid reportId, ReportData data)
        {
            var tplFile = GetReportTemplateFile(reportId);
            if (!File.Exists(tplFile)) return ServiceResult<FilePayload>.NotFound();
            var tplText = File.ReadAllText(tplFile);
            var template = Handlebars.Compile(tplText);
            var html = template(data);

            // obtain a report name for file naming
            var nameFile = GetReportNameFile(reportId);
            var reportName = File.Exists(nameFile) ? File.ReadAllText(nameFile) : reportId.ToString();

            // If an environment-provided Chromium executable path exists (set by container), prefer it
            var envChrome = Environment.GetEnvironmentVariable("CHROME_PATH");
            if (!string.IsNullOrEmpty(envChrome) && File.Exists(envChrome))
            {
                _chromeExecutablePath = envChrome;
            }

            // Use the shared Chrome executable path; if not present, download into mapped chrome/ folder on first run
            var chromeFolder = Path.Combine(GetAppStorageRoot(), "chrome");
            if (string.IsNullOrEmpty(_chromeExecutablePath) || !File.Exists(_chromeExecutablePath))
            {
                lock (_chromeDownloadLock)
                {
                    // re-check inside lock
                    if (string.IsNullOrEmpty(_chromeExecutablePath) || !File.Exists(_chromeExecutablePath))
                    {
                        var browserFetcher = new BrowserFetcher(new BrowserFetcherOptions { Path = chromeFolder });
                        var downloadTask = browserFetcher.DownloadAsync(BrowserFetcher.DefaultChromiumRevision);
                        downloadTask.GetAwaiter().GetResult();
                        _chromeExecutablePath = browserFetcher.RevisionInfo(BrowserFetcher.DefaultChromiumRevision).ExecutablePath;
                    }
                }
            }

            var launchOptions = new LaunchOptions
            {
                Headless = true,
                ExecutablePath = _chromeExecutablePath,
                Args = new[] { "--no-sandbox", "--disable-setuid-sandbox" }
            };
            using var browser = await Puppeteer.LaunchAsync(launchOptions);
            using var page = await browser.NewPageAsync();
            await page.SetContentAsync(html);

            var pdfOptions = new PdfOptions
            {
                PrintBackground = true
            };
            var pdfStream = await page.PdfStreamAsync(pdfOptions);
            var payload = new FilePayload { Stream = pdfStream, ContentType = "application/pdf", FileName = $"{reportName}.pdf" };
            return ServiceResult<FilePayload>.Ok(payload);
        }

        /// <summary>Recreates the report index file by scanning all existing reports.</summary>
        public ServiceResult<object> ReindexReports()
        {
            try
            {
                var reportsRoot = GetReportsRoot();
                var indexFile = GetReportIndexFile();

                // Ensure app reports directory exists
                Directory.CreateDirectory(reportsRoot);
                var reportDirs = Directory.GetDirectories(reportsRoot);

                lock (_reportIndexLock)
                {
                    var indexEntries = new List<string>(reportDirs.Length);

                    foreach (var reportDir in reportDirs)
                    {
                        var dirName = Path.GetFileName(reportDir);
                        if (Guid.TryParse(dirName, out var reportId))
                        {
                            var nameFile = GetReportNameFile(reportId);
                            var reportName = File.Exists(nameFile) ? File.ReadAllText(nameFile) : string.Empty;
                            indexEntries.Add($"{reportId}\t{reportName}");
                        }
                    }

                    // Write the new index file
                    File.WriteAllLines(indexFile, indexEntries);
                }

                return ServiceResult<object>.Ok(new { message = "Report index recreated successfully" });
            }
            catch (Exception ex)
            {
                return ServiceResult<object>.InternalServerError($"Failed to reindex reports: {ex.Message}");
            }
        }
    }
}
