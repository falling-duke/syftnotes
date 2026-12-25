using Microsoft.AspNetCore.Builder;

namespace StudyStash.Library;

/// <summary>Where every web server Syft Notes runs starts from: the library, Claude's door, setup's pages.</summary>
public static class WebServer
{
    /// <summary>
    /// ASP.NET's slim builder, without its watch for changed settings files. Left alone, it watches the folder the program
    /// was started in and everything under it, and launchd starts the background library in "/": the whole disk. When a
    /// folder is renamed, that watch lists everything in it, following links, so one with a link back up to itself is
    /// listed over and over: the library reached 96 GB of memory. Syft Notes has no appsettings.json to watch for.
    /// </summary>
    public static WebApplicationBuilder CreateBuilder() => WebApplication.CreateSlimBuilder(new WebApplicationOptions
    {
        ContentRootPath = AppContext.BaseDirectory,
        Args = ["--hostBuilder:reloadConfigOnChange=false"],
    });
}
