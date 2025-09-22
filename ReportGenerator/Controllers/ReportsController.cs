using Microsoft.AspNetCore.Mvc;
using ReportGenerator.Models;
using ReportGenerator.Services;
using HandlebarsDotNet;
using PuppeteerSharp;
using System.Text;
using System.Text.Json;

namespace ReportGenerator.Controllers
{
    /// <summary>
    /// Controller exposing endpoints to create, update and render reports and manage their assets.
    /// </summary>
    [ApiController]
    [Route("[controller]")]
    public class ReportsController : ControllerBase
    {
        private readonly IReportService _reportService;

        /// <summary>Creates a new ReportsController.</summary>
        public ReportsController(IReportService reportService)
        {
            _reportService = reportService;
        }

        /// <summary>
        /// Retrieves a list of all reports.
        /// </summary>
        /// <remarks>
        /// Returns a JSON array where each item contains the report_id (GUID) and report_name (string).
        /// Example response:
        /// [{ "report_id": "00000000-0000-0000-0000-000000000000", "report_name": "E2E Report" }]
        /// </remarks>
        /// <returns>A list of reports with their IDs and names.</returns>
        [HttpGet]
        [Produces("application/json")]
        [ProducesResponseType(typeof(object[]), 200)]
        public IActionResult GetReports()
        {
            var res = _reportService.GetReports();
            if (res.StatusCode == 200) return Ok(res.Value);
            return StatusCode(res.StatusCode, res.ErrorMessage);
        }

        /// <summary>
        /// Creates a new report with the given name and template.
        /// </summary>
        /// <remarks>
        /// Request body schema: ReportRequest
        /// {
        ///   "reportName": "My Report",       // required, string
        ///   "template": "<h1>{{title}}</h1>" // required, Handlebars template string
        /// }
        ///
        /// Responses:
        /// - 201 Created: returns the GUID of the created report (application/json)
        /// - 200 OK: id returned when report already exists or deduplicated
        /// - 400 Bad Request: validation error
        ///
        /// Example create (curl):
        /// curl -X POST http://localhost:8080/reports -H "Content-Type: application/json" -d '{"reportName":"E2E Report","template":"<h1>{{title}}</h1>"}'
        /// </remarks>
        /// <param name="request">The report name and template.</param>
        /// <returns>The ID of the created report.</returns>
        [HttpPost]
        [Consumes("application/json")]
        [Produces("application/json")]
        [ProducesResponseType(typeof(System.Guid), 201)]
        [ProducesResponseType(typeof(System.Guid), 200)]
        public IActionResult CreateReport([FromBody] ReportRequest request)
        {
            var res = _reportService.CreateReport(request);
            if (res.StatusCode == 201) return Created($"/reports/{res.Value}", res.Value);
            if (res.StatusCode == 200) return Ok(res.Value);
            return StatusCode(res.StatusCode, res.ErrorMessage);
        }

        /// <summary>
        /// Retrieves the template for a specific report.
        /// </summary>
        /// <remarks>
        /// Response: 200 text/plain contains the Handlebars template string stored for the report.
        /// Example: "<html>...{{title}}...</html>"
        /// </remarks>
        /// <param name="reportId">The ID of the report.</param>
        /// <returns>The template of the report.</returns>
        [HttpGet("{reportId}")]
        [Produces("text/plain")]
        [ProducesResponseType(typeof(string), 200)]
        [ProducesResponseType(404)]
        public IActionResult GetReport(Guid reportId)
        {
            var res = _reportService.GetReport(reportId);
            if (res.StatusCode == 200) return Ok(res.Value);
            if (res.StatusCode == 404) return NotFound(res.ErrorMessage);
            return StatusCode(res.StatusCode, res.ErrorMessage);
        }

        /// <summary>
        /// Generates HTML by applying data to the template of a specific report.
        /// </summary>
        /// <remarks>
        /// Request body schema: ReportData (a dictionary of named values used by the Handlebars template).
        /// Example:
        /// { "title": "Hello", "items": ["a","b"] }
        ///
        /// Response: 200 text/html with rendered HTML.
        /// </remarks>
        /// <param name="reportId">The ID of the report.</param>
        /// <param name="data">The data to apply to the template.</param>
        /// <returns>The generated HTML.</returns>
        [HttpPost("{reportId}/html")]
        [Consumes("application/json")]
        [Produces("text/html")]
        [ProducesResponseType(typeof(string), 200)]
        [ProducesResponseType(404)]
        public IActionResult GenerateHtml(Guid reportId, [FromBody] ReportData data)
        {
            var res = _reportService.GenerateHtml(reportId, data);
            if (res.StatusCode == 200) return Content(res.Value?.ToString() ?? "", "text/html");
            if (res.StatusCode == 404) return NotFound(res.ErrorMessage);
            return StatusCode(res.StatusCode, res.ErrorMessage);
        }

        /// <summary>
        /// Lists assets for a report.
        /// </summary>
        /// <remarks>
        /// Response: 200 application/json array of relative asset paths stored under the report's assets directory.
        /// Example: ["images/logo.png", "css/styles.css"]
        /// </remarks>
        [HttpGet("{reportId}/assets")]
        [Produces("application/json")]
        [ProducesResponseType(typeof(string[]), 200)]
        public IActionResult ListAssets(Guid reportId)
        {
            var res = _reportService.ListAssets(reportId);
            if (res.StatusCode == 200) return Ok(res.Value);
            return StatusCode(res.StatusCode, res.ErrorMessage);
        }

        /// <summary>
        /// Downloads a report asset.
        /// </summary>
        /// <remarks>
        /// Path parameter: assetPath is relative to the report's assets folder. Path traversal is blocked; encoded ".." will be rejected.
        /// Responses:
        /// - 200: file content with provided content-type
        /// - 400: bad request (invalid path)
        /// - 404: file not found
        /// </remarks>
        [HttpGet("{reportId}/assets/{*assetPath}")]
        [Produces("application/octet-stream")]
        [ProducesResponseType(200)]
        [ProducesResponseType(400)]
        [ProducesResponseType(404)]
        public async Task<IActionResult> GetAsset(Guid reportId, string assetPath)
        {
            var res = await _reportService.GetAsset(reportId, assetPath);
            if (res.StatusCode == 200 && res.Value != null)
            {
                var payload = res.Value;
                payload.Stream.Position = 0;
                return File(payload.Stream, payload.ContentType, payload.FileName);
            }
            if (res.StatusCode == 400) return BadRequest(res.ErrorMessage);
            if (res.StatusCode == 404) return NotFound(res.ErrorMessage);
            return StatusCode(res.StatusCode, res.ErrorMessage);
        }

        /// <summary>
        /// Uploads a report asset.
        /// </summary>
        /// <remarks>
        /// Uploads the raw binary body to be stored under the report's assets folder with the supplied assetPath.
        /// The request Content-Type is stored as the asset content type.
        /// Example: POST /reports/{reportId}/assets/images/logo.png (body = binary image). Returns 204 No Content on success.
        /// </remarks>
        [HttpPost("{reportId}/assets/{*assetPath}")]
        [Consumes("application/octet-stream")]
        [ProducesResponseType(204)]
        [ProducesResponseType(400)]
        public async Task<IActionResult> UploadAsset(Guid reportId, string assetPath)
        {
            using var ms = new MemoryStream();
            await Request.Body.CopyToAsync(ms);
            ms.Position = 0;
            var ct = Request.ContentType;
            var res = await _reportService.UploadAsset(reportId, assetPath, ct, ms);
            if (res.StatusCode == 204) return NoContent();
            if (res.StatusCode == 400) return BadRequest(res.ErrorMessage);
            return StatusCode(res.StatusCode, res.ErrorMessage);
        }

        /// <summary>
        /// Updates the name and/or template for a specific report.
        /// </summary>
        /// <remarks>
        /// Request body schema: ReportRequest (same as create). Returns 204 No Content on success.
        /// </remarks>
        /// <param name="reportId">The ID of the report.</param>
        /// <param name="request">The new report name and/or template.</param>
        /// <returns>No content if successful.</returns>
        [HttpPost("{reportId}")]
        [Consumes("application/json")]
        [ProducesResponseType(204)]
        [ProducesResponseType(404)]
        public IActionResult UpdateReport(Guid reportId, [FromBody] ReportRequest request)
        {
            var res = _reportService.UpdateReport(reportId, request);
            if (res.StatusCode == 204) return NoContent();
            if (res.StatusCode == 404) return NotFound(res.ErrorMessage);
            return StatusCode(res.StatusCode, res.ErrorMessage);
        }

        /// <summary>
        /// Generates a PDF by applying data to the template of a specific report and converting the HTML to PDF.
        /// </summary>
        /// <remarks>
        /// Request body schema: ReportData. Response: 200 application/pdf with binary PDF. If Chromium is not available the service may attempt to download the required revision on first use (can be slow).
        /// Example (curl): curl -X POST http://localhost:8080/reports/{reportId}/pdf -H "Content-Type: application/json" -d '{"title":"Hello"}' --output report.pdf
        /// </remarks>
        /// <param name="reportId">The ID of the report.</param>
        /// <param name="data">The data to apply to the template.</param>
        /// <returns>The generated PDF file.</returns>
        [HttpPost("{reportId}/pdf")]
        [Consumes("application/json")]
        [Produces("application/pdf")]
        [ProducesResponseType(200)]
        [ProducesResponseType(404)]
        public async Task<IActionResult> GeneratePdf(Guid reportId, [FromBody] ReportData data)
        {
            var res = await _reportService.GeneratePdf(reportId, data);
            if (res.StatusCode == 200 && res.Value != null)
            {
                var payload = res.Value;
                payload.Stream.Position = 0;
                return File(payload.Stream, payload.ContentType, payload.FileName);
            }
            if (res.StatusCode == 404) return NotFound(res.ErrorMessage);
            return StatusCode(res.StatusCode, res.ErrorMessage);
        }
    }
}
