namespace ReportGenerator.Models
{
    /// <summary>
    /// Represents a persisted report definition.
    /// </summary>
    public class Report
    {
        /// <summary>The unique identifier of the report.</summary>
        public Guid ReportId { get; set; }
        /// <summary>The human-readable name of the report.</summary>
        public string ReportName { get; set; } = string.Empty;
        /// <summary>The Handlebars template used to generate the report content.</summary>
        public string Template { get; set; } = string.Empty;
    }
}
