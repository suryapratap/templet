using Microsoft.AspNetCore.Mvc;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.StaticFiles;

namespace ReportGenerator.Controllers
{
    /// <summary>
    /// Controller that exposes shared top-level asset endpoints under /assets.
    /// Shared assets are stored under the configured appstorage/assets folder.
    /// </summary>
    [ApiController]
    [Route("assets")]
    public class AssetsController : ControllerBase
    {
        private string GetAppStorageRoot()
        {
            var env = Environment.GetEnvironmentVariable("APP_STORAGE_PATH");
            if (!string.IsNullOrEmpty(env)) return env;
            return Path.Combine(Directory.GetCurrentDirectory(), "appstorage");
        }

        private string GetSharedAssetsRoot() => Path.Combine(GetAppStorageRoot(), "assets");

        private static bool TryResolveSafePath(string root, string assetPath, out string fullPath)
        {
            fullPath = string.Empty;
            if (assetPath == null) return false;
            // reject obvious traversal in decoded form
            var decoded = Uri.UnescapeDataString(assetPath);
            if (decoded.Contains("..") || decoded.Contains("../") || decoded.Contains("..\\") || decoded.StartsWith("/") || decoded.StartsWith("\\"))
            {
                return false;
            }
            // normalize separators and trim leading slashes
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
            var provider = new FileExtensionContentTypeProvider();
            if (provider.TryGetContentType(path, out var contentType)) return contentType;
            return "application/octet-stream";
        }

        /// <summary>
        /// Lists shared assets available under appstorage/assets.
        /// </summary>
        [HttpGet]
        public IActionResult ListAssets()
        {
            var root = GetSharedAssetsRoot();
            if (!Directory.Exists(root)) return new OkObjectResult(Array.Empty<string>());
            var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
            var relative = files.Select(f => Path.GetRelativePath(root, f).Replace("\\", "/")).ToList();
            return new OkObjectResult(relative);
        }

        /// <summary>
        /// Returns a single shared asset by path.
        /// </summary>
        [HttpGet("{**assetPath}")]
        public IActionResult GetAsset(string assetPath)
        {
            var root = GetSharedAssetsRoot();
            if (!TryResolveSafePath(root, assetPath, out var full)) return BadRequest("Invalid asset path.");
            if (!System.IO.File.Exists(full)) return NotFound();
            var stream = System.IO.File.OpenRead(full);
            var contentType = GetContentTypeForFile(full);
            return File(stream, contentType, Path.GetFileName(full));
        }

        /// <summary>
        /// Uploads a shared asset to appstorage/assets/{assetPath}. The request body is the file content.
        /// </summary>
        [HttpPost("{**assetPath}")]
        public async Task<IActionResult> UploadAsset(string assetPath)
        {
            var root = GetSharedAssetsRoot();
            // Resolve and validate the requested path first to prevent any traversal-based directory creation
            if (!TryResolveSafePath(root, assetPath, out var full)) return BadRequest("Invalid asset path.");
            var contentType = Request.ContentType;
            // Simple whitelist: allow common static types
            var allowed = new[] { "image/png", "image/jpeg", "image/gif", "text/css", "application/javascript", "application/octet-stream", "text/plain" };
            if (contentType != null && !allowed.Contains(contentType, StringComparer.OrdinalIgnoreCase))
            {
                return BadRequest("Content-Type not allowed for uploads.");
            }
            // Create the parent directory (and any missing intermediate folders) after the path has been validated
            var dir = Path.GetDirectoryName(full);
            if (string.IsNullOrEmpty(dir)) dir = root;
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            using var fs = System.IO.File.Create(full);
            await Request.Body.CopyToAsync(fs);
            return NoContent();
        }
    }
}
