using Microsoft.AspNetCore.Builder;

namespace StudyStash.Library;

/// <summary>Where every web server Syft Notes runs starts from: the library, Claude's door, setup's pages.</summary>
public static class WebServer
{
    /// <summary>
    /// ASP.NET's slim builder, without its watch for changed settings files. Left alone, it watches the folder the program
    /// was started in and everything under it, and launchd starts the background library in "/": every file changed
    /// anywhere on the Mac came through it. Syft Notes has no appsettings.json, so there's nothing to watch for.
    /// </summary>
    public static WebApplicationBuilder CreateBuilder() => WebApplication.CreateSlimBuilder(new WebApplicationOptions
    {
        ContentRootPath = AppContext.BaseDirectory,
        Args = ["--hostBuilder:reloadConfigOnChange=false"],
    });
}
