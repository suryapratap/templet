namespace ReportGenerator.Models
{
    /// <summary>
    /// Data model used when generating a report from a template.
    /// </summary>
    public class ReportData
    {
        /// <summary>Key/value pairs used by the template.</summary>
        public Dictionary<string, object> Data { get; set; } = new Dictionary<string, object>();

        /// <summary>Provides an example ReportData for documentation.</summary>
        public static ReportData Example => new ReportData
        {
            Data = new Dictionary<string, object>
            {
                { "title", "Sample Report" },
                { "body", "This is an example report generated for documentation." },
                { "items", new[] { "a", "b", "c" } }
            }
        };
    }
}
