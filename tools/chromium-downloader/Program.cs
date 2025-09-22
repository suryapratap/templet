using System;
using System.Threading.Tasks;
using PuppeteerSharp;

/// <summary>
/// Small tool that downloads the Chromium revision used by PuppeteerSharp into /chromium.
/// The PuppeteerSharp package version is inherited from the solution-level <c>PuppeteerSharpVersion</c>
/// defined in <c>Directory.Build.props</c> so the downloader and main project stay synchronized.
/// </summary>
class Program
{
    /// <summary>
    /// Entry point. Downloads the Chromium binary into /chromium and prints the executable path.
    /// </summary>
    static async Task Main()
    {
        var folder = "/chromium";
        var browserFetcher = new BrowserFetcher(new BrowserFetcherOptions { Path = folder });
        var rev = BrowserFetcher.DefaultChromiumRevision;
        Console.WriteLine("Downloading Chromium revision: " + rev);
        await browserFetcher.DownloadAsync(rev);
        var exe = browserFetcher.RevisionInfo(rev).ExecutablePath;
        Console.WriteLine("Chromium executable: " + exe);
    }
}
