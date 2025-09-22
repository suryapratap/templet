using System;
using System.Threading.Tasks;
using ReportGenerator;
using Microsoft.AspNetCore.Mvc;
using ReportGenerator.Models;

namespace ReportGenerator.Services
{
    /// <summary>Service contract for report CRUD, templating and asset operations.</summary>
    public interface IReportService
    {
        /// <summary>Returns a list of available reports.</summary>
        ServiceResult<object[]> GetReports();
        /// <summary>Creates a new report from the provided request.</summary>
        ServiceResult<Guid> CreateReport(ReportRequest request);
        /// <summary>Gets the template for a report.</summary>
        ServiceResult<string> GetReport(Guid reportId);
        /// <summary>Generates HTML for a report given data.</summary>
        ServiceResult<string> GenerateHtml(Guid reportId, ReportData data);
        /// <summary>Generates a PDF for a report given data.</summary>
        Task<ServiceResult<FilePayload>> GeneratePdf(Guid reportId, ReportData data);
        /// <summary>Updates report metadata and template.</summary>
        ServiceResult<object> UpdateReport(Guid reportId, ReportRequest request);
        // Asset management
        /// <summary>Lists assets associated with a report.</summary>
        ServiceResult<string[]> ListAssets(Guid reportId);
        /// <summary>Retrieves a specific asset for download.</summary>
        Task<ServiceResult<FilePayload>> GetAsset(Guid reportId, string assetPath);
        /// <summary>Uploads an asset for a report. The contentType should be the request's Content-Type header.</summary>
        Task<ServiceResult<object>> UploadAsset(Guid reportId, string assetPath, string? contentType, Stream content);
        /// <summary>Recreates the report index file by scanning all existing reports.</summary>
        ServiceResult<object> ReindexReports();
    }
}
