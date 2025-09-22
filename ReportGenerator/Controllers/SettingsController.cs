using Microsoft.AspNetCore.Mvc;
using ReportGenerator.Services;

namespace ReportGenerator.Controllers
{
    /// <summary>
    /// Controller for application settings and maintenance endpoints.
    /// </summary>
    [ApiController]
    [Route("[controller]")]
    public class SettingsController : ControllerBase
    {
        private readonly IReportService _reportService;

        /// <summary>Creates a new SettingsController.</summary>
        public SettingsController(IReportService reportService)
        {
            _reportService = reportService;
        }

        /// <summary>
        /// Health check endpoint.
        /// </summary>
        /// <returns>No content result indicating the service is healthy.</returns>
        [HttpGet("/health")]
        [ProducesResponseType(204)]
        public IActionResult Health()
        {
            return NoContent();
        }

        /// <summary>
        /// Recreates the report index file by scanning all existing reports.
        /// </summary>
        /// <returns>No content result indicating the reindex operation completed.</returns>
        [HttpPost("reindex")]
        [ProducesResponseType(204)]
        public IActionResult Reindex()
        {
            var result = _reportService.ReindexReports();
            if (result.StatusCode == 200)
                return NoContent();

            return StatusCode(result.StatusCode, result.ErrorMessage);
        }
    }
}