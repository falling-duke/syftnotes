using Microsoft.Extensions.Configuration;
using StudyStash.Library;

namespace StudyStash.Core.Tests;

public class WebServerTests
{
    /// <summary>The background library starts in "/", so a server watching its folder for settings watches the whole
    /// disk, and a renamed folder with a link back up to itself filled the memory (96 GB).</summary>
    [Fact]
    public void AServerWatchesNoFolder()
    {
        var builder = WebServer.CreateBuilder();

        Assert.DoesNotContain(((IConfigurationBuilder)builder.Configuration).Sources.OfType<FileConfigurationSource>(), s => s.ReloadOnChange);
        Assert.Equal(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory), Path.TrimEndingDirectorySeparator(builder.Environment.ContentRootPath));
    }
}
