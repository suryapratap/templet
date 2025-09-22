using System;

namespace ReportGenerator.Services
{
    /// <summary>
    /// Generic service result used to return typed payloads from services while carrying a status and optional error message.
    /// Controllers should map this to appropriate ActionResults.
    /// </summary>
    /// <typeparam name="T">Type of the value returned on success.</typeparam>
    public class ServiceResult<T>
    {
        /// <summary>
        /// HTTP-style status code representing the result (e.g., 200, 201, 400, 404).
        /// </summary>
        public int StatusCode { get; set; }

        /// <summary>
        /// The typed value returned on success; null for NoContent or error results.
        /// </summary>
        public T? Value { get; set; }

        /// <summary>
        /// Optional error message for non-success results.
        /// </summary>
        public string? ErrorMessage { get; set; }

        /// <summary>Creates a successful 200 OK result with a value.</summary>
        public static ServiceResult<T> Ok(T value) => new ServiceResult<T> { StatusCode = 200, Value = value };

        /// <summary>Creates a 201 Created result with a value.</summary>
        public static ServiceResult<T> Created(T value) => new ServiceResult<T> { StatusCode = 201, Value = value };

        /// <summary>Creates a 204 No Content result.</summary>
        public static ServiceResult<T> NoContent() => new ServiceResult<T> { StatusCode = 204 };

        /// <summary>Creates a 404 Not Found result with an optional message.</summary>
        public static ServiceResult<T> NotFound(string? message = null) => new ServiceResult<T> { StatusCode = 404, ErrorMessage = message };

        /// <summary>Creates a 400 Bad Request result with an optional message.</summary>
        public static ServiceResult<T> BadRequest(string? message = null) => new ServiceResult<T> { StatusCode = 400, ErrorMessage = message };

        /// <summary>Creates a 500 Internal Server Error result with an optional message.</summary>
        public static ServiceResult<T> InternalServerError(string? message = null) => new ServiceResult<T> { StatusCode = 500, ErrorMessage = message };
    }

    /// <summary>
    /// Represents a file payload returned from a service: stream, content type and a suggested file name.
    /// Controllers should convert this into FileStreamResult or equivalent.
    /// </summary>
    public class FilePayload
    {
        /// <summary>The file stream. Position should be set by the caller before returning if necessary.</summary>
        public System.IO.Stream Stream { get; set; } = null!;

        /// <summary>The MIME content type of the stream.</summary>
        public string ContentType { get; set; } = "application/octet-stream";

        /// <summary>Suggested file name for downloads.</summary>
        public string FileName { get; set; } = string.Empty;
    }
}
