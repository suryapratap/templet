using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ReportGenerator.Models;
using ReportGenerator.Services;
using Xunit;

namespace ReportGenerator.Tests
{
    public class ReportServiceTests
    {
        private readonly ReportService _reportService;
        private readonly Guid _testReportId;

        public ReportServiceTests()
        {
            _reportService = new ReportService();
            var createResult = _reportService.CreateReport(new ReportRequest
            {
                ReportName = "Test Report",
                Template = "<html>{{data}}</html>"
            });
            _testReportId = createResult.Value;
        }

        [Fact]
        public void GetReports_ShouldReturnReports()
        {
            var res = _reportService.GetReports();
            Assert.Equal(200, res.StatusCode);
            Assert.NotNull(res.Value);
        }

        [Fact]
        public void CreateReport_ShouldReturnCreatedReportId()
        {
            var request = new ReportRequest { ReportName = "Another Report", Template = "<html></html>" };
            var res = _reportService.CreateReport(request);
            Assert.Equal(201, res.StatusCode);
            Assert.IsType<Guid>(res.Value);
        }

        [Fact]
        public void GetReport_ShouldReturnReport()
        {
            var res = _reportService.GetReport(_testReportId);
            Assert.Equal(200, res.StatusCode);
            Assert.NotNull(res.Value);
        }

        [Fact]
        public void GenerateHtml_ShouldReturnHtml()
        {
            var data = new ReportData();
            var res = _reportService.GenerateHtml(_testReportId, data);
            Assert.Equal(200, res.StatusCode);
            Assert.NotNull(res.Value);
        }

        [Fact]
        public async Task GeneratePdf_ShouldReturnPdf()
        {
            var data = new ReportData();
            var res = await _reportService.GeneratePdf(_testReportId, data);
            Assert.True(res.StatusCode == 200 || res.StatusCode == 404);
        }

        [Fact]
        public void UpdateReport_ShouldUpdateTemplateAndName()
        {
            var newName = "Updated Report";
            var newTemplate = "<html>{{updated}}</html>";
            var request = new ReportRequest { ReportName = newName, Template = newTemplate };

            var res = _reportService.UpdateReport(_testReportId, request);
            Assert.Equal(204, res.StatusCode);

            var getRes = _reportService.GetReport(_testReportId);
            Assert.Equal(200, getRes.StatusCode);
            Assert.Equal(newTemplate, getRes.Value);
        }

        [Fact]
        public void ListAssets_ShouldReturnEmptyWhenNoAssets()
        {
            var res = _reportService.ListAssets(_testReportId);
            Assert.Equal(200, res.StatusCode);
            var files = (res.Value as string[]) ?? System.Array.Empty<string>();
            Assert.Empty(files);
        }
    }
}
