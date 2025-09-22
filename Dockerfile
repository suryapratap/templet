FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
EXPOSE 80

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY ["Directory.Build.props", "./"]
COPY ["ReportGenerator/ReportGenerator.csproj", "ReportGenerator/"]
RUN dotnet restore "ReportGenerator/ReportGenerator.csproj"
COPY . .
WORKDIR "/src/ReportGenerator"
RUN dotnet publish "ReportGenerator.csproj" -c Release -o /app/publish
RUN dotnet restore /src/tools/chromium-downloader/ChromiumDownloader.csproj \
    && dotnet run --project /src/tools/chromium-downloader -c Release --no-restore

# Final image: use slim runtime and copy the pre-downloaded Chromium into it
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app

# Install dependencies required for Chromium - comprehensive list
RUN apt-get update && apt-get install -y \
    fonts-liberation \
    libasound2 \
    libatk-bridge2.0-0 \
    libatk1.0-0 \
    libatspi2.0-0 \
    libcairo2 \
    libcups2 \
    libdbus-1-3 \
    libdrm2 \
    libgbm1 \
    libglib2.0-0 \
    libgtk-3-0 \
    libnspr4 \
    libnss3 \
    libpango-1.0-0 \
    libpangocairo-1.0-0 \
    libx11-6 \
    libx11-xcb1 \
    libxcb1 \
    libxcomposite1 \
    libxcursor1 \
    libxdamage1 \
    libxext6 \
    libxfixes3 \
    libxi6 \
    libxkbcommon0 \
    libxrandr2 \
    libxrender1 \
    libxshmfence1 \
    libxss1 \
    libxtst6 \
    ca-certificates \
    && rm -rf /var/lib/apt/lists/*

# Copy chromium from build image
COPY --from=build /chromium /chromium
# Set CHROME_PATH to the stable symlink created in the build stage
ENV CHROME_PATH="/chromium/chrome"

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "ReportGenerator.dll"]
