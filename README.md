ReportGenerator

This is a small ASP.NET Core Web API that generates HTML and PDF reports using Handlebars.NET and PuppeteerSharp.

Build & run locally

- dotnet build
- dotnet run --project src/ReportGenerator.csproj

Container (recommended: SDK-style build and push to local registry at localhost:5000)

Use the .NET SDK image to build and publish, then use the SDK or runtime image to create the container.

Example (PowerShell) — build and push using SDK container:

1. Publish the app
   dotnet publish src/ReportGenerator.csproj -c Release -o out

2. Build the image using the SDK or runtime image (example uses a simple runtime image)
   docker build -t localhost:5000/reportgenerator:latest .

3. Push to your local registry
   docker push localhost:5000/reportgenerator:latest

Alternative: use a multi-stage Dockerfile generated from the SDK container or GitHub Actions to build and push images in CI.

Notes
- Chrome/Chromium is downloaded by PuppeteerSharp on first PDF creation into a local 'chrome' folder. Persist or pre-download in production if needed.
- Assets are stored under 'assets/{reportId}/' relative to the app working directory.
- Tests: dotnet test

Docker and Chromium notes
- The repository centralizes the PuppeteerSharp package version in `Directory.Build.props` via the `PuppeteerSharpVersion` MSBuild property. This ensures the application and the build-time downloader use the same PuppeteerSharp version and Chromium revision.
- A small tool lives at `tools/chromium-downloader` and is invoked during the Docker multi-stage build to pre-download the exact Chromium revision PuppeteerSharp requires. The Dockerfile copies the downloaded files to `/chromium` and sets the environment variable `CHROME_PATH=/chromium/chrome` so the runtime uses the pre-bundled browser.

How the Dockerfile picks the version
- The downloader tool references `$(PuppeteerSharpVersion)` (defined in `Directory.Build.props`). To change the PuppeteerSharp version used by the image and the app, update `PuppeteerSharpVersion` in `Directory.Build.props` and rebuild the Docker image.

Quick image build (PowerShell):
```
dotnet publish src/ReportGenerator.csproj -c Release -o out
docker build -t localhost:5000/reportgenerator:latest .
docker run --rm -p 8080:80 localhost:5000/reportgenerator:latest
```

API Reference
=============
All endpoints are relative to the application base URL. By default the Project profile serves at http://localhost:8080 (HTTP) and https://localhost:8081 (HTTPS). When running the Container profile the host may map container ports — e.g. http://localhost:8090 -> container:80.

Scalar UI & OpenAPI
- Scalar UI (interactive API reference): /scalar
- OpenAPI JSON: /openapi/v1.json
- Health endpoints: /health (204 No Content), /healthz (diagnostic JSON)

Report management
-----------------
1) GET /reports
- Description: List available reports.
- Response: 200 application/json — array of objects { report_id: GUID, report_name: string }
- Example (curl):
  curl http://localhost:8080/reports

2) POST /reports
- Description: Create a new report. Request body must include a name and a Handlebars template.
- Request JSON schema (ReportRequest):
  {
    "reportName": "My Report",    // string, required
    "template": "<h1>{{title}}</h1>" // string, Handlebars template, required
  }
- Responses:
  - 201 Created: application/json — created report GUID
  - 200 OK: application/json — id when already exists or deduplicated
  - 400 Bad Request: validation error
- Examples:
  curl -s -X POST http://localhost:8080/reports \
    -H "Content-Type: application/json" \
    -d '{"reportName":"E2E Report","template":"<h1>{{title}}</h1>"}'

  http POST :8080/reports reportName="E2E Report" template="<h1>{{title}}</h1>"

3) GET /reports/{reportId}
- Description: Retrieve the raw Handlebars template for the report (plain text).
- Responses:
  - 200 text/plain — template string
  - 404 Not Found
- Example:
  curl http://localhost:8080/reports/<reportId>

4) POST /reports/{reportId}
- Description: Update report metadata (name) and template. Request body same as ReportRequest.
- Responses:
  - 204 No Content — success
  - 404 Not Found

Rendering
---------
5) POST /reports/{reportId}/html
- Description: Render HTML by applying provided data to the report template.
- Request body: ReportData — key/value object passed to the Handlebars template. Example:
  { "title": "Hello", "items": ["a","b"] }
- Responses:
  - 200 text/html — rendered HTML
  - 404 Not Found
- Example:
  curl -s -X POST http://localhost:8080/reports/<reportId>/html \
    -H "Content-Type: application/json" \
    -d '{"title":"Hello"}'

6) POST /reports/{reportId}/pdf
- Description: Render HTML and convert to PDF using PuppeteerSharp/Chromium.
- Request body: ReportData
- Responses:
  - 200 application/pdf — binary PDF
  - 404 Not Found
- Notes: On first use PuppeteerSharp may download Chromium into appstorage/chrome unless CHROME_PATH is set.
- Example:
  curl -s -X POST http://localhost:8080/reports/<reportId>/pdf \
    -H "Content-Type: application/json" \
    -d '{"title":"PDF"}' --output report.pdf

Assets
------
7) GET /reports/{reportId}/assets
- Description: List report-scoped assets (relative paths under the report's assets folder).
- Response: 200 application/json — array of strings

8) GET /reports/{reportId}/assets/{**assetPath}
- Description: Download a report asset. Path traversal is blocked.
- Responses:
  - 200 file content
  - 400 Bad Request (invalid path)
  - 404 Not Found

9) POST /reports/{reportId}/assets/{**assetPath}
- Description: Upload binary data as a report asset. The Content-Type header is stored with the asset.
- Request body: binary stream (application/octet-stream or specific type like image/png)
- Responses:
  - 204 No Content — success
  - 400 Bad Request — invalid path or disallowed mime
- Example (curl):
  curl -X POST http://localhost:8080/reports/<reportId>/assets/images/logo.png \
    -H "Content-Type: application/octet-stream" --data-binary @logo.png

Shared assets
- GET /assets
- GET /assets/{**assetPath}
- POST /assets/{**assetPath}

Security and hardening notes
---------------------------
- Validate assetPath inputs to prevent path traversal. This sample implementation rejects encoded ".." and verifies resolved paths stay under the expected root.
- Enforce file size and type limits for uploads.
- For production, prefer object storage (S3/Blob) instead of local file system.

Examples file
-------------
The repository includes ReportGenerator.http with runnable examples (curl/httpie/REST Client). Update the baseUrl to your local host/port before running.

Support
-------
If you want I can also add a short Quickstart script or Postman collection. Let me know which format you prefer.

