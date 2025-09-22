namespace ReportGenerator.Models
{
    /// <summary>
    /// Request payload for creating or updating a report.
    /// </summary>
    public class ReportRequest
    {
        /// <summary>The report name.</summary>
        public string ReportName { get; set; } = string.Empty;
        /// <summary>The Handlebars template text.</summary>
        public string Template { get; set; } = string.Empty;

        /// <summary>Provides an example instance of ReportRequest for documentation.</summary>
        public static ReportRequest Example => new ReportRequest
        {
            ReportName = "E2E Report",
            Template = "<html><body><h1>{{title}}</h1><p>{{body}}</p></body></html>"
        };
    }
}
